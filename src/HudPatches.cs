using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HammerPull
{
    [HarmonyPatch(typeof(Hud))]
    internal static class HudPatches
    {
        private static Button _pullButton;

        private static Piece HoveredOrSelected(Hud hud)
        {
            Piece hovered = Traverse.Create(hud).Field("m_hoveredPiece").GetValue<Piece>();
            return hovered != null ? hovered : Player.m_localPlayer?.GetSelectedPiece();
        }

        [HarmonyPostfix]
        [HarmonyPatch("Update")]
        private static void Update_Postfix(Hud __instance)
        {
            Player player = Player.m_localPlayer;
            bool menuOpen = player != null && Hud.IsPieceSelectionVisible();

            if (menuOpen && HammerPullPlugin.ShowButton.Value && _pullButton == null)
                CreateButton(__instance);

            if (_pullButton != null)
            {
                bool show = menuOpen && HammerPullPlugin.ShowButton.Value &&
                            PullService.HasRequirements(player.GetSelectedPiece());
                if (_pullButton.gameObject.activeSelf != show)
                    _pullButton.gameObject.SetActive(show);
            }

            if (menuOpen && HammerPullPlugin.PullKey.Value.IsDown())
                PullService.Pull(HoveredOrSelected(__instance));
        }

        private static string PathOf(Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        private static void CreateButton(Hud hud)
        {
            InventoryGui gui = InventoryGui.instance;
            if (gui == null || gui.m_takeAllButton == null) return;
            if (hud.m_requirementItems == null || hud.m_requirementItems.Length == 0) return;

            Transform reqParent = hud.m_requirementItems[0].transform.parent;
            GameObject window = Traverse.Create(hud).Field("m_pieceSelectionWindow").GetValue<GameObject>();
            HammerPullPlugin.Log($"requirements path: {PathOf(reqParent)} (activeInHierarchy={reqParent.gameObject.activeInHierarchy})");
            if (window != null)
                HammerPullPlugin.Log($"selection window path: {PathOf(window.transform)} rect={((RectTransform)window.transform).rect}");

            // Parent to the piece selection window itself so the button is visible whenever the menu is.
            Transform parent = window != null ? window.transform : reqParent;
            GameObject go = Object.Instantiate(gui.m_takeAllButton.gameObject, parent, false);
            go.name = "HammerPullButton";
            go.transform.localScale = Vector3.one;
            go.transform.SetAsLastSibling();

            // Strip gamepad hint helpers that would bind to the original's key.
            foreach (UIGamePad pad in go.GetComponentsInChildren<UIGamePad>(true))
                Object.Destroy(pad);

            Button button = go.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => PullService.Pull(Player.m_localPlayer?.GetSelectedPiece()));
            button.interactable = true;

            TMP_Text label = go.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = "Pull";

            // Anchor just outside the window's bottom-right corner.
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 1f);
            rt.sizeDelta = new Vector2(100f, 34f);
            rt.anchoredPosition = new Vector2(0f, -6f);

            _pullButton = button;
            HammerPullPlugin.Log($"Pull button created under '{PathOf(parent)}'");
        }
    }
}
