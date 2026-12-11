// UX-01 explicit navigation regions (approved 11 Dec 2026). Put on a container: while the focus is inside it,
// the D-pad and left stick only move between items inside it (MenuNav.Move). Leaving a region is explicit:
// the screen's own input (LT/RT on Match, A/B between Settings categories and rows) calls MenuNav.FocusRegion,
// which lands on the item last focused there. Screens that declare no region navigate as before.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    public class NavRegion : MonoBehaviour
    {
        public string Title;     // the region's name ("MATCH SETTINGS")
        public Text Caption;     // optional: its caption, drawn at full strength while the region is active
        // Containers elsewhere in the hierarchy that belong to this region too (Match: the footer's START belongs to
        // the Queue region).
        public readonly List<Transform> Also = new List<Transform>();

        static readonly List<NavRegion> live = new List<NavRegion>();
        void OnEnable() { if (!live.Contains(this)) live.Add(this); }
        void OnDisable() { live.Remove(this); }

        public static NavRegion Of(GameObject go)
        {
            if (go == null) return null;
            var link = go.GetComponent<NavRegionLink>();
            if (link != null) return link.Region;
            var r = go.GetComponentInParent<NavRegion>();
            if (r != null) return r;
            for (int i = 0; i < live.Count; i++)
            {
                var l = live[i];
                if (l == null) continue;
                for (int j = 0; j < l.Also.Count; j++) if (l.Also[j] != null && go.transform.IsChildOf(l.Also[j])) return l;
            }
            return null;
        }

        public bool Holds(GameObject go) => go != null && Of(go) == this;
    }

    // An item that belongs to a region other than its parents' (Match: each section card sits inside its section
    // but navigates with the other two cards, in the SECTIONS region).
    public class NavRegionLink : MonoBehaviour
    {
        public NavRegion Region;
        // The item sits behind its region's content (a backing card): MenuNav checks it is on top at its padding
        // edge instead of its centre, where the content covers it (0.75.6 bug: the cards were never focusable).
        public bool BehindContent;
    }
}
