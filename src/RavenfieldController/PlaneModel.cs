// Our own planes that only fly past (An-26 with the enemy's paratroopers, A-10 with your laser-guided strike). No Unity in here.
namespace RavenfieldController
{
    internal class PlaneSpec
    {
        public string Id, Model;
        public float Down;              // the file's zero is the ground it would stand on: how far that hangs under the middle of the game's plane (m)
        public P3[] Hubs = new P3[0];   // the propellers' hubs in the file's space (piece "prop", zero in the hub, turns about z)
        public float Radius;            // of a propeller
        public float Pitch;             // of the game's engine loop; its own plane has .8

        // Same numbers as PROPS and PR in docs/vehicles/source/planes/an26.py (project files).
        public static readonly PlaneSpec An26 = new PlaneSpec { Id = "an26", Model = "an26", Down = 3f, Hubs = new[] { new P3(-3.95f, 3.09f, 4.48f), new P3(3.95f, 3.09f, 4.48f) }, Radius = 1.95f, Pitch = .8f };
        public static readonly PlaneSpec A10 = new PlaneSpec { Id = "a10", Model = "a10", Down = 2.5f, Pitch = 1.25f };       // two jets: higher than any propeller plane
        public static readonly PlaneSpec[] All = { An26, A10 };
    }
}
