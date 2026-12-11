// UX-01 explicit navigation regions (approved 11 Dec 2026). Put on a container: while the focus is inside it,
// the D-pad and left stick only move between items inside it (MenuNav.Move). Leaving a region is explicit:
// the screen's own input (LT/RT on Match, A/B between Settings categories and rows) calls MenuNav.FocusRegion,
// which lands on the item last focused there. Screens that declare no region navigate as before.
using UnityEngine;

namespace RavenfieldController
{
    public class NavRegion : MonoBehaviour
    {
        public string Title;   // shown in prompts / the region header ("MATCH SETTINGS")
    }
}
