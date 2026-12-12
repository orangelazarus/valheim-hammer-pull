using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace HammerPull
{
    internal static class PullService
    {
        private static readonly System.Reflection.MethodInfo CheckAccessMethod =
            AccessTools.Method(typeof(Container), "CheckAccess", new[] { typeof(long) });

        private static bool ContainerAccess(Container c, long playerId) =>
            CheckAccessMethod == null || (bool)CheckAccessMethod.Invoke(c, new object[] { playerId });

        public static bool HasRequirements(Piece piece) =>
            piece != null && piece.m_resources != null &&
            piece.m_resources.Any(r => r != null && r.m_resItem != null && r.m_amount > 0);

        /// <summary>
        /// Top up the player's inventory to one more build's worth of the piece's materials than they can already
        /// build: partial materials are filled in to one build, and if they already have enough for N builds, it
        /// pulls enough for N+1. Limited only by free inventory space.
        /// </summary>
        public static void Pull(Piece piece)
        {
            Player player = Player.m_localPlayer;
            if (player == null || !HasRequirements(piece)) return;

            Inventory playerInv = player.GetInventory();

            // Items already requested from a MultiUserChest chest count as carried, so a quick second press
            // asks for the next build instead of re-requesting the one still on the way.
            var reqs = piece.m_resources
                .Where(r => r?.m_resItem != null && r.m_amount > 0)
                .Select(r =>
                {
                    string name = r.m_resItem.m_itemData.m_shared.m_name;
                    return (name, perBuild: r.m_amount, have: playerInv.CountItems(name) + MucBridge.PendingAmount(name));
                })
                .ToList();

            int builds = reqs.Min(r => r.have / r.perBuild);

            // name -> amount still needed
            var needs = new List<KeyValuePair<string, int>>();
            foreach (var r in reqs)
            {
                int need = (builds + 1) * r.perBuild - r.have;
                if (need > 0) needs.Add(new KeyValuePair<string, int>(r.name, need));
            }

            List<Container> containers = FindContainers(player);
            var pulled = new List<string>();
            var missing = new List<string>();
            bool inventoryFull = false;

            foreach (var kv in needs)
            {
                string name = kv.Key;
                int remaining = kv.Value;
                int got = 0;

                foreach (Container container in containers)
                {
                    if (remaining <= 0 || inventoryFull) break;
                    Inventory cInv = container.GetInventory();
                    if (cInv == null || cInv.CountItems(name) <= 0) continue;

                    // IsUsable only lets these through when MultiUserChest is installed.
                    bool viaMuc = IsOpenByOtherPlayer(container);
                    if (!viaMuc) EnsureOwnership(container);

                    foreach (ItemDrop.ItemData item in cInv.GetAllItems().Where(i => i.m_shared.m_name == name).ToList())
                    {
                        if (remaining <= 0) break;
                        int take = Mathf.Min(remaining, item.m_stack);

                        ItemDrop.ItemData clone = item.Clone();
                        clone.m_stack = take;
                        if (!playerInv.CanAddItem(clone, take))
                        {
                            inventoryFull = true;
                            break;
                        }

                        int moved = viaMuc ? MucBridge.Request(container, item, playerInv, player, take)
                                           : (playerInv.AddItem(clone) && cInv.RemoveItem(item, take) ? take : 0);
                        if (moved <= 0)
                        {
                            inventoryFull = true;
                            break;
                        }
                        remaining -= moved;
                        got += moved;
                    }
                }

                string display = Localization.instance.Localize(name);
                if (got > 0) pulled.Add($"{got} {display}");
                if (remaining > 0) missing.Add($"{remaining} {display}");
            }

            var lines = new List<string>();
            if (pulled.Count > 0) lines.Add("Pulled " + string.Join(", ", pulled));
            if (inventoryFull) lines.Add("Inventory full");
            if (missing.Count > 0) lines.Add("Missing: " + string.Join(", ", missing));
            player.Message(MessageHud.MessageType.Center, string.Join("\n", lines));
        }

        private static List<Container> FindContainers(Player player)
        {
            Vector3 pos = player.transform.position;
            float range = HammerPullPlugin.Range.Value;
            long playerId = player.GetPlayerID();
            var seen = new HashSet<Container>();

            foreach (Collider col in Physics.OverlapSphere(pos, range, ~0, QueryTriggerInteraction.Collide))
            {
                Container c = col.GetComponentInParent<Container>();
                if (c == null || seen.Contains(c)) continue;
                if (!IsUsable(c, playerId)) continue;
                seen.Add(c);
            }

            return seen.OrderBy(c => Vector3.Distance(pos, c.transform.position)).ToList();
        }

        private static bool IsUsable(Container c, long playerId)
        {
            if (c.GetInventory() == null) return false;
            if (c.GetComponent<TombStone>() != null) return false;
            ZNetView nview = c.GetComponent<ZNetView>();
            if (nview == null || !nview.IsValid()) return false;
            if (!MucBridge.Available && IsOpenByOtherPlayer(c)) return false;
            if (!ContainerAccess(c, playerId)) return false;
            if (!PrivateArea.CheckAccess(c.transform.position, 0f, false, false)) return false;
            return true;
        }

        /// <summary>
        /// True if another player has the chest open. Container.IsInUse() is only set on the client that owns the
        /// chest, so on ours it's always false for someone else's open chest; the owner syncs it to the ZDO instead.
        /// </summary>
        private static bool IsOpenByOtherPlayer(Container c)
        {
            ZNetView nview = c.GetComponent<ZNetView>();
            return nview != null && nview.IsValid() && !nview.IsOwner() &&
                   nview.GetZDO().GetInt(ZDOVars.s_inUse) == 1;
        }

        private static void EnsureOwnership(Container c)
        {
            ZNetView nview = c.GetComponent<ZNetView>();
            if (nview != null && nview.IsValid() && !nview.IsOwner())
                nview.ClaimOwnership();
        }
    }
}
