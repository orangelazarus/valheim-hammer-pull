using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HammerPull
{
    /// <summary>
    /// Adds a "Pull Materials [G]" hint next to the hammer menu's own hints
    /// (Add Favorite / Search / Close Menu), by copying the "Close Menu [Esc]" row.
    /// </summary>
    [HarmonyPatch(typeof(Hud), "Update")]
    internal static class MenuHintPatch
    {
        private static GameObject _row;
        private static int _frames, _attempts;
        private static bool _dumped;
        private const int MaxAttempts = 10;

        private static void Postfix()
        {
            if (_row != null || !HammerPullPlugin.ShowKeyHint.Value) return;
            if (Player.m_localPlayer == null || !Hud.IsPieceSelectionVisible()) { _frames = 0; return; }

            // Retry a few times after the menu opens; its hints may appear a few frames late.
            if (_attempts >= MaxAttempts || ++_frames % 15 != 0) return;
            _attempts++;

            List<Component> texts = AllTexts();
            Component anchor = texts.FirstOrDefault(t => Matches(GetText(t), "close menu"))
                               ?? texts.FirstOrDefault(t => Matches(GetText(t), "esc"));
            if (anchor == null)
            {
                if (_attempts >= MaxAttempts) Dump(texts, "Could not find the hammer menu's 'Close Menu [Esc]' hint");
                return;
            }

            // Row = the ancestor whose parent holds several hint rows side by side.
            Transform row = null;
            for (Transform p = anchor.transform; p.parent != null; p = p.parent)
            {
                int rowsWithText = p.parent.Cast<Transform>().Count(c => c.gameObject.activeSelf && HasText(c));
                if (rowsWithText >= 3) { row = p; break; }
            }
            if (row == null)
            {
                if (_attempts >= MaxAttempts) Dump(texts, $"Found '{GetText(anchor)}' at {PathOf(anchor.transform)} but not its hint bar");
                return;
            }

            GameObject copy = Object.Instantiate(row.gameObject, row.parent, false);
            copy.name = "HammerPullHint";
            copy.transform.SetSiblingIndex(row.GetSiblingIndex()); // just before Close Menu

            // Game components on the row (localization, key display) would rewrite our text.
            foreach (MonoBehaviour mb in copy.GetComponentsInChildren<MonoBehaviour>(true))
            {
                string ns = mb.GetType().Namespace ?? "";
                if (!ns.StartsWith("UnityEngine") && !ns.StartsWith("TMPro")) Object.DestroyImmediate(mb);
            }

            Component[] rowTexts = TextsIn(copy.transform).ToArray();
            HintText hint = copy.AddComponent<HintText>();
            hint.Key = rowTexts.FirstOrDefault(t => Matches(GetText(t), "esc"));
            hint.Label = rowTexts.FirstOrDefault(t => t != hint.Key);
            hint.Apply();
            copy.SetActive(true);
            _row = copy;

            HammerPullPlugin.Log($"Added Pull hint to {PathOf(row.parent)} (copied '{row.name}', texts: {string.Join(", ", rowTexts.Select(t => t.name))})");
        }

        private static bool Matches(string text, string wanted) =>
            text != null && text.Trim().Equals(wanted, System.StringComparison.OrdinalIgnoreCase);

        private static List<Component> AllTexts() =>
            Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Cast<Component>()
                .Concat(Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
                .Where(c => c.gameObject.activeInHierarchy)
                .ToList();

        private static IEnumerable<Component> TextsIn(Transform t) =>
            t.GetComponentsInChildren<TMP_Text>(true).Cast<Component>().Concat(t.GetComponentsInChildren<Text>(true));

        private static bool HasText(Transform t) => TextsIn(t).Any();

        internal static string GetText(Component c) =>
            c is TMP_Text tmp ? tmp.text : c is Text txt ? txt.text : null;

        internal static void SetText(Component c, string value)
        {
            if (c is TMP_Text tmp) { if (tmp.text != value) tmp.text = value; }
            else if (c is Text txt) { if (txt.text != value) txt.text = value; }
        }

        private static void Dump(List<Component> texts, string reason)
        {
            if (_dumped) return;
            _dumped = true;
            HammerPullPlugin.LogWarn(reason + ". Visible texts:\n" + string.Join("\n",
                texts.Select(t => $"  '{GetText(t)?.Replace("\n", " ")}' @ {PathOf(t.transform)}")));
        }

        private static string PathOf(Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }
    }

    /// <summary>Keeps the hint row's text set, in case anything rewrites it.</summary>
    internal class HintText : MonoBehaviour
    {
        public Component Label;
        public Component Key;

        public void Apply()
        {
            string key = HammerPullPlugin.PullKey.Value.ToString();
            if (Key != null) MenuHintPatch.SetText(Key, key);
            if (Label != null) MenuHintPatch.SetText(Label, Key != null ? "Pull Materials" : $"Pull Materials [{key}]");
        }

        private void LateUpdate() => Apply();
    }
}
