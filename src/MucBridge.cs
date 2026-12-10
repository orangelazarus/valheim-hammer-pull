using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace HammerPull
{
    /// <summary>
    /// Optional MultiUserChest support. MUC lets several players use one chest at once: the player who opened it
    /// first keeps ownership and everyone else asks them to move items. So we must not claim ownership of a chest
    /// someone else has open; instead we send the same request MUC sends when a second player drags an item out.
    /// Everything is looked up by reflection, so without MUC (or with an incompatible version) <see cref="Available"/>
    /// is false and callers skip chests other players have open.
    /// </summary>
    internal static class MucBridge
    {
        private const string MucGuid = "com.maxsch.valheim.MultiUserChest";

        /// <summary>How long a request may stay unanswered before we stop counting it (e.g. the owner disconnected).</summary>
        private const float PendingTimeout = 10f;

        // RemoveItemFromChest(Container, ItemData, Inventory destination, Vector2i to, ZDOID sender, int dragAmount,
        //                     ItemData switchItem) -> RequestChestRemove, or null if the local player owns the chest
        private static readonly MethodInfo RemoveItemFromChest =
            BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(MucGuid)
                ? AccessTools.Method("MultiUserChest.ContainerHandler:RemoveItemFromChest")
                : null;

        private static readonly FieldInfo RequestDragAmount =
            RemoveItemFromChest == null ? null : AccessTools.Field(RemoveItemFromChest.ReturnType, "dragAmount");

        private static readonly PropertyInfo RequestId =
            RemoveItemFromChest == null ? null : AccessTools.Property(RemoveItemFromChest.ReturnType, "RequestID");

        private static readonly System.Type ResponseType =
            RemoveItemFromChest == null ? null : AccessTools.TypeByName("MultiUserChest.RequestChestRemoveResponse");

        private static readonly PropertyInfo ResponseSourceId =
            ResponseType == null ? null : AccessTools.Property(ResponseType, "SourceID");

        public static bool Available => RemoveItemFromChest != null && RequestDragAmount != null;

        private struct Pending
        {
            public string ItemName;
            public int Amount;
            public float Time;
        }

        // MUC request id -> items requested but not yet received
        private static readonly Dictionary<int, Pending> PendingRequests = new Dictionary<int, Pending>();

        /// <summary>
        /// Ask the chest's owner to send us items. They arrive when the owner replies; MUC drops them at the player's
        /// feet if they no longer fit. Returns the amount requested (0 if MUC refused, e.g. no room).
        /// </summary>
        public static int Request(Container container, ItemDrop.ItemData item, Inventory playerInv, Player player, int amount)
        {
            string name = item.m_shared.m_name;
            object request = RemoveItemFromChest.Invoke(null, new object[]
            {
                container, item, playerInv, new Vector2i(-1, -1), player.GetZDOID(), amount, null
            });
            if (request == null) return amount; // we own the chest after all; MUC moved the items directly

            int requested = (int)RequestDragAmount.GetValue(request);
            if (requested > 0 && RequestId != null)
            {
                PendingRequests[(int)RequestId.GetValue(request)] =
                    new Pending { ItemName = name, Amount = requested, Time = Time.time };
            }
            return requested;
        }

        /// <summary>Amount of an item requested from MUC chests that hasn't arrived yet.</summary>
        public static int PendingAmount(string itemName)
        {
            if (PendingRequests.Count == 0) return 0;

            var expired = new List<int>();
            int total = 0;
            foreach (var kv in PendingRequests)
            {
                if (Time.time - kv.Value.Time > PendingTimeout) expired.Add(kv.Key);
                else if (kv.Value.ItemName == itemName) total += kv.Value.Amount;
            }
            foreach (int id in expired) PendingRequests.Remove(id);
            return total;
        }

        /// <summary>Stop counting a request once MUC handles the owner's reply (whether it succeeded or not).</summary>
        [HarmonyPatch]
        private static class ResponsePatch
        {
            private static bool Prepare() => Available && ResponseType != null && ResponseSourceId != null;

            // RPC_RequestItemRemoveResponse(Inventory, RequestChestRemoveResponse) adds the items to the inventory.
            private static MethodBase TargetMethod() =>
                AccessTools.Method("MultiUserChest.InventoryHandler:RPC_RequestItemRemoveResponse",
                    new[] { typeof(Inventory), ResponseType });

            private static void Prefix(object response)
            {
                if (response != null) PendingRequests.Remove((int)ResponseSourceId.GetValue(response));
            }
        }
    }
}
