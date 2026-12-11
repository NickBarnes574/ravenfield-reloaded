// Spec Ops radio script (v0.67.7, Nick 2026-12-09): who is speaking, what they are called, and the rewritten lines.
// Unity-free so tests/run.sh checks it. The game still decides WHEN each line plays (SpecOpsDialog); we only swap the
// words, the speaker name and the portrait as IngameDialog.PrintActorText is called (RadioPrintPatch).
//
// Lines are matched exactly against the game's own text (SpecOpsDialog line tables, game build 2020.3 / Dec 2026),
// so a line we don't know (other modes, Ravenscript mods) passes through untouched.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace RavenfieldController
{
    internal enum RadioRole { None, Control, Command, Overwatch, SquadBlue, SquadRed, Pilot }

    internal static class RadioScript
    {
        public const int CallsignMax = 12;
        public const string TeamTag = "<team=teamf>";   // the game's tag for "the player's team name"

        // Role from the game's pose string and override name (SpecOpsDialog constants).
        public static RadioRole RoleOf(string pose, string overrideName)
        {
            string p = (pose ?? "").Trim().ToLowerInvariant();
            if (overrideName == "PILOT") return RadioRole.Pilot;
            switch (p)
            {
                case "p advisor": case "p advisor tense": return RadioRole.Control;
                case "p unknown": return RadioRole.Command;
                case "p eyes": case "p eyes nvg": case "p eyes intel": return RadioRole.Overwatch;
                case "p talon": case "p talon nvg": case "p grunt": return RadioRole.SquadBlue;
                case "p gruntred": case "p gruntred frown": case "p gruntred grin": return RadioRole.SquadRed;
            }
            return RadioRole.None;   // custom-skin squad portraits ("p runtime ...") and anything else keep the game's
        }

        public static string Portrait(RadioRole r)
        {
            switch (r)
            {
                case RadioRole.Control: return "portraits.control.jpg";
                case RadioRole.Command: return "portraits.command.jpg";
                case RadioRole.Overwatch: return "portraits.overwatch.jpg";
                case RadioRole.SquadBlue: return "portraits.squad_blue.jpg";
                case RadioRole.SquadRed: return "portraits.squad_red.jpg";
                case RadioRole.Pilot: return "portraits.pilot.jpg";
            }
            return null;
        }

        // Role line under the screen (Nick's mock 2026-12-09). "" for speakers we don't know.
        public static string RoleLabel(RadioRole r)
        {
            switch (r)
            {
                case RadioRole.Control: case RadioRole.Command: return "COMMAND";
                case RadioRole.Overwatch: return "RECONNAISSANCE";
                case RadioRole.Pilot: return "AIR SUPPORT";
                case RadioRole.SquadBlue: case RadioRole.SquadRed: return "FIRETEAM";
            }
            return "";
        }

        // Speaker name. Squad mates keep the game's override (their actor name, e.g. VIPER-2); its "TALON" fallback
        // (everyone else dead) becomes the callsign. Returns null = keep the game's name.
        public static string NameOf(RadioRole r, string overrideName, string callsign)
        {
            switch (r)
            {
                case RadioRole.Control: return "BADGER-6";
                case RadioRole.Command: return "ROMEO-6";
                case RadioRole.Overwatch: return "MISFIT-3";
                case RadioRole.Pilot: return "DUSTOFF";
                case RadioRole.SquadBlue:
                case RadioRole.SquadRed:
                    if (string.IsNullOrEmpty(overrideName) || overrideName == "TALON") return string.IsNullOrEmpty(callsign) ? null : callsign;
                    return null;
            }
            return null;
        }

        // Cleans what the player typed: capitals, letters/digits/space/hyphen, max 12, trimmed. "" = game default.
        public static string Clean(string raw)
        {
            var sb = new StringBuilder();
            foreach (char c in (raw ?? "").ToUpperInvariant())
            {
                if (sb.Length >= CallsignMax) break;
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || (c == ' ' && sb.Length > 0 && sb[sb.Length - 1] != ' ')) sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        // "RED DOG" -> "Red Dog" for use inside sentences.
        public static string Spoken(string callsign)
        {
            if (string.IsNullOrEmpty(callsign)) return TeamTag;
            var sb = new StringBuilder();
            bool start = true;
            foreach (char c in callsign)
            {
                sb.Append(start ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c));
                start = c == ' ' || c == '-';
            }
            return sb.ToString();
        }

        // How the radio addresses you in a line (Nick 2026-12-09): your own number, "Red-1", not the team "Red".
        // Without a callsign the game's team tag stays (TALON / team name), as the game says it.
        public static string Addressed(string callsign) { return string.IsNullOrEmpty(callsign) ? TeamTag : Spoken(callsign) + "-1"; }

        // Squad actor name for attacker index i (0 = player): "VIPER-1".
        public static string ActorName(string callsign, int i) { return callsign + "-" + (i + 1); }

        // COOP-04c (Nick 11 Dec): in co-op each player's squad goes by that player's callsign (RED-1, RED-2 / BLUE-1,
        // BLUE-2). A guest with no callsign, or the host's, carries on the host's numbering so no two soldiers share
        // a name. hostCount = the host plus the host's AI. Returns the guest squad's prefix and first number.
        public static string GuestPrefix(string hostCs, string guestCs) { return !string.IsNullOrEmpty(guestCs) && guestCs != hostCs ? guestCs : hostCs; }
        public static int GuestFirst(string hostCs, string guestCs, int hostCount) { return GuestPrefix(hostCs, guestCs) == hostCs ? hostCount + 1 : 1; }
        // Guest AI number k (0-based): the guest is -1 (or the next host number), its AI follow.
        public static string GuestAiName(string hostCs, string guestCs, int hostCount, int k) { return GuestPrefix(hostCs, guestCs) + "-" + (GuestFirst(hostCs, guestCs, hostCount) + 1 + k); }
        // What the guest calls itself: its own callsign when it has a distinct one, else null (keep the name).
        public static string GuestSelfName(string hostCs, string guestCs) { return !string.IsNullOrEmpty(guestCs) && guestCs != hostCs ? guestCs + "-1" : null; }

        // Rewrites a known game line. pick(n) returns 0..n-1. Unknown lines are returned unchanged.
        public static string Rewrite(string text, string callsign, Func<int, int> pick)
        {
            if (string.IsNullOrEmpty(text)) return text;
            Build();
            for (int i = 0; i < rules.Count; i++)
            {
                var m = rules[i].Match.Match(text);
                if (!m.Success) continue;
                var pool = rules[i].Lines;
                int k = pool.Length == 1 ? 0 : Math.Max(0, Math.Min(pool.Length - 1, pick(pool.Length)));
                return pool[k].Replace("{cs}", Addressed(callsign)).Replace("{0}", m.Groups["a"].Value).Replace("{1}", m.Groups["b"].Value);
            }
            return text;
        }

        // ---------- co-op squad radioman relays (Nick 11 Dec) ----------
        // The co-op host sends "#relay|<routine>|<listener>" spoken by the other squad's radioman when a radio event
        // went to the other player only. Returns the line ("Red-2, Blue-2. Misfit-3 spotted enemy activity in our
        // AO."), or null when it isn't a relay marker. Unknown routines get a generic line.
        public const string RelayTag = "#relay|";
        public static bool IsRelay(string text) { return text != null && text.StartsWith(RelayTag, StringComparison.Ordinal); }

        public static string Relay(string text, string speaker, Func<int, int> pick)
        {
            if (!IsRelay(text)) return null;
            var parts = text.Substring(RelayTag.Length).Split('|');
            string routine = parts.Length > 0 ? parts[0] : "", to = parts.Length > 1 ? parts[1] : "";
            string[] pool;
            if (!RelayLines.TryGetValue(routine, out pool)) pool = RelayGeneric;
            string toS = string.IsNullOrEmpty(to) ? "All stations" : Spoken(to);
            string fromS = string.IsNullOrEmpty(speaker) ? "" : Spoken(speaker);
            string head = fromS == "" ? toS + ". " : Pick(RelayHeads, pick).Replace("{to}", toS).Replace("{from}", fromS) + " ";
            return head + Pick(pool, pick);
        }

        // The listener's radioman answers: "#ack|<relayer>" -> "Copy, Blue-2. Keeping our eyes open."
        public const string AckTag = "#ack|";
        public static bool IsAck(string text) { return text != null && text.StartsWith(AckTag, StringComparison.Ordinal); }
        public static string Ack(string text, Func<int, int> pick)
        {
            if (!IsAck(text)) return null;
            string who = text.Substring(AckTag.Length);
            string w = string.IsNullOrEmpty(who) ? "" : Spoken(who);
            return Pick(w == "" ? AckBare : AckLines, pick).Replace("{from}", w);
        }

        static string Pick(string[] pool, Func<int, int> pick)
        {
            int k = pool.Length == 1 ? 0 : Math.Max(0, Math.Min(pool.Length - 1, pick(pool.Length)));
            return pool[k];
        }

        // Radio call openers ({to} = who is called, {from} = who is calling).
        internal static readonly string[] RelayHeads = { "{to}, {from}.", "{to}, this is {from}.", "{from} to {to}.", "{to}, {from}, over." };

        internal static readonly string[] RelayGeneric =
        {
            "Be advised, we've got enemy activity in our AO.",
            "Heads up, things are heating up on our side.",
            "Enemy movement near our position. Stay sharp.",
        };

        internal static readonly Dictionary<string, string[]> RelayLines = new Dictionary<string, string[]>
        {
            { "IncomingPatrol", new[] {
                "Misfit-3 has an enemy patrol moving on our position.",
                "Be advised, enemy patrol inbound on us.",
                "Patrol heading our way. We may need to go quiet.",
                "Misfit-3 is tracking a patrol toward our AO.",
                "Got a foot patrol closing on us. Watch your flank.",
                "Enemy patrol on the move near us. Keep your heads down.",
            } },
            { "IncomingHelicopter", new[] {
                "Misfit-3 reports an enemy vehicle moving into our AO.",
                "Be advised, enemy vehicle in our area.",
                "We've got wheels or rotors inbound on our side.",
                "Enemy vehicle closing on our position. Watch the roads.",
                "Misfit-3 spotted a hostile vehicle near us.",
                "Vehicle moving into our sector. Could be trouble.",
            } },
            { "PatrolInvestigating", new[] {
                "Patrol is poking around our area. Contact likely.",
                "Misfit-3 says a patrol is investigating near us.",
                "Something spooked a patrol on our side. They're searching.",
                "Hostiles are sniffing around our position.",
                "Patrol's checking out a noise near us. Stand by.",
            } },
            { "SpottedDefenders", new[] {
                "Misfit-3 spotted enemy activity in our AO.",
                "Eyes on hostiles at our objective.",
                "We've got defenders at our target. Moving to engage.",
                "Objective's guarded on our side. Counting heads now.",
                "Enemy presence confirmed at our objective.",
                "Hostiles dug in at our target. Working the angles.",
            } },
            { "AreaClear", new[] {
                "Our area is clear. Moving on.",
                "Our objective area is secure.",
                "Target area clear on our side.",
                "We're clear here. Pushing to the next one.",
                "All hostiles down at our objective.",
                "Area secure. No more movement on our side.",
            } },
            { "TakingFire", new[] {
                "We're in contact, taking fire!",
                "Troops in contact at our position!",
                "Taking fire! We're engaged!",
                "Contact! Contact! We're under fire!",
                "We're getting shot at over here!",
                "Engaging hostiles, we've got rounds incoming!",
            } },
        };

        internal static readonly string[] AckLines =
        {
            "Copy, {from}.",
            "Copy that, {from}. Eyes open.",
            "Roger, {from}. We'll keep watch.",
            "Good copy, {from}. Stay safe out there.",
            "Understood, {from}. Holding tight.",
            "Solid copy, {from}.",
            "Roger that. Thanks for the heads up, {from}.",
            "Copy, {from}. We'll watch our flank.",
        };
        static readonly string[] AckBare = { "Copy.", "Roger that.", "Good copy.", "Understood." };

        public static bool Known(string text) { Build(); foreach (var r in rules) if (r.Match.IsMatch(text ?? "")) return true; return false; }

        struct Rule { public Regex Match; public string[] Lines; }
        static List<Rule> rules;

        static void Build()
        {
            if (rules != null) return;
            rules = new List<Rule>();
            for (int i = 0; i + 1 < Script.Length; i += 2)
            {
                string pat = "^" + Regex.Escape(Script[i][0]).Replace("\\{0}", "(?<a>.+?)").Replace("\\{1}", "(?<b>.+?)") + "$";
                rules.Add(new Rule { Match = new Regex(pat, RegexOptions.Singleline), Lines = Script[i + 1] });
            }
        }

        // Pairs: { game line }, { our lines (one is picked) }. {0} = place or vehicle, {1} = player name, {cs} = callsign.
        // Listed in the order the game's tables are (SpecOpsDialog), with the speaker in the comment.
        internal static readonly string[][] Script =
        {
            // Mission start, Badger-6 (blue HQ) / Romeo-6 (red HQ)
            new[] { "<team=teamf>, the mission is go." }, new[] { "{cs}, Badger-6. You are cleared to proceed.", "{cs}, Badger-6. Mission is a go. Good hunting.", "{cs}, Badger-6. You're green. Execute.", "{cs}, Badger-6. Clock's running. Move out.", "{cs}, Badger-6. You have the go. Keep it tight." },
            new[] { "<team=teamf>, the mission is go. Today's operation is supported by a recon operator." }, new[] { "{cs}, Badger-6. Mission is a go. Misfit-3 is on station to support you.", "{cs}, Badger-6. You're green. Misfit-3 has overwatch.", "{cs}, Badger-6. Execute. You've got Misfit-3 watching over you today.", "{cs}, Badger-6. Mission is go. Recon is up, Misfit-3 has your back." },
            new[] { "EYES, do you read?" }, new[] { "Misfit-3, Badger-6. Radio check.", "Misfit-3, Badger-6. How copy?", "Misfit-3, Badger-6. Confirm you're on station.", "Misfit-3, this is Badger-6. Comm check." },
            new[] { "I'm in position with eyes on <team=teamf>." }, new[] { "Badger-6, Misfit-3. Loud and clear. In position with eyes on {cs}.", "Badger-6, Misfit-3. Read you five by five. I have {cs} in sight.", "Misfit-3 here. On station, eyes on {cs}.", "Badger-6, Misfit-3. Set. I've got {cs} on glass." },
            new[] { "Great!\nEYES will be relaying enemy movement." }, new[] { "Good copy.\nMisfit-3 will call out enemy movement.", "Roger.\nMisfit-3 will feed you enemy movement.", "Outstanding.\nMisfit-3 will keep you posted on hostiles.", "Copy.\nListen for Misfit-3, they'll spot for you." },
            new[] { "That should give you an edge today." }, new[] { "Use it. Stay quiet and stay out of sight.", "That's your advantage. Don't waste it.", "Let them see the enemy so you don't have to.", "Stay patient and let the intel work for you." },
            new[] { "Good luck team!" }, new[] { "Badger-6 out.", "Good luck. Badger-6 out.", "Bring everyone home. Badger-6 out.", "Godspeed, {cs}. Badger-6 out." },
            new[] { "Move swiftly and quietly." }, new[] { "{cs}, Romeo-6. You have the green light. Move fast and stay quiet.", "{cs}, Romeo-6. You're cleared hot. In and out, no noise.", "{cs}, Romeo-6. Green light. Stay in the shadows.", "{cs}, Romeo-6. Execute. Speed and silence." },
            // Control replies
            new[] { "Great job, keep it up!" }, new[] { "Good copy, {cs}. Continue mission.", "Badger-6 copies. Solid work.", "Good effect, {cs}. Keep pushing.", "Badger-6 copies. Nice work, stay on it.", "Copy all, {cs}. You're making good time." },
            new[] { "Nice one team!" }, new[] { "Badger-6 copies. Solid work.", "Copy that. Keep it moving, {cs}.", "Good work, {cs}. On to the next.", "Badger-6 copies. That's how it's done.", "Copy, {cs}. Clean job." },
            new[] { "Keep it up, <team=teamf>!" }, new[] { "Copy that. Keep it moving, {cs}.", "Good copy, {cs}. Continue mission.", "Stay on it, {cs}.", "Badger-6 copies. Keep the pressure on.", "Good copy, {cs}. Don't slow down." },
            new[] { "You can do it, <team=teamf>!" }, new[] { "Copy contact, {cs}. Get to cover and push through.", "Copy, {cs}. Find cover, then fix and flank.", "Badger-6 copies contact. Fight through, {cs}.", "Stay in it, {cs}. Win the firefight and move." },
            new[] { "Keep your heads down!" }, new[] { "Keep your heads down, {cs}. Badger-6 standing by.", "Copy, {cs}. Get low and stay low.", "Badger-6 copies. Stay in cover, {cs}.", "Keep your heads down, {cs}. Don't give them a target." },
            new[] { "HQ copies all." }, new[] { "Romeo-6 copies.", "Romeo-6, copy all.", "Romeo-6 copies. Carry on.", "Understood. Romeo-6 out." },
            new[] { "Affirmative." }, new[] { "Acknowledged.", "Copy.", "Roger that." },
            new[] { "Roger." }, new[] { "Understood. Proceed.", "Roger. Continue.", "Copy. Carry on.", "Good copy." },
            new[] { "Splendid." }, new[] { "Acknowledged. Good work.", "Good work. Carry on.", "Copy. Well done.", "Noted. Nice job." },
            // Squad: area clear
            new[] { "{0} is clear!" }, new[] { "{0} is clear.", "{0} secured. No further contacts.", "{0} clear. Nothing moving.", "{0} is ours.", "Clear at {0}." },
            new[] { "The area is clear!" }, new[] { "Area clear.", "Area's clear.", "Nothing left moving here.", "We're clear." },
            new[] { "Area secured." }, new[] { "Area secured. Moving on.", "Area secure. Pushing on.", "Secured. Let's move.", "Area's locked down." },
            new[] { "Clear!" }, new[] { "Clear.", "All clear.", "Clear here." },
            new[] { "All targets neutralized at {0}." }, new[] { "Last hostile down at {0}.", "{0} is clean. All hostiles down.", "No more hostiles at {0}.", "That's the last of them at {0}." },
            // Squad: patrol neutralized
            new[] { "Enemy patrol has been neutralized!" }, new[] { "Patrol neutralized.", "Patrol's down.", "Patrol eliminated.", "That patrol won't be reporting in." },
            new[] { "Enemy patrol is no more." }, new[] { "Patrol is down. No alarm raised.", "Patrol's done. Quiet and clean.", "Patrol dropped. Nobody heard a thing.", "Patrol's out of the picture." },
            new[] { "We neutralized an enemy patrol." }, new[] { "Enemy patrol down.", "Patrol neutralized.", "Took out a patrol.", "One patrol down." },
            // Squad: defenders spotted
            new[] { "I see targets at {0}." }, new[] { "Contacts at {0}.", "Got targets at {0}.", "Eyes on hostiles at {0}.", "Hostiles visible at {0}." },
            new[] { "I've got movement over at {0}." }, new[] { "Movement at {0}.", "Something moving at {0}.", "Got eyes on movement, {0}.", "Movement, {0}. Watch it." },
            new[] { "Targets spotted at {0}." }, new[] { "Hostiles at {0}.", "Targets at {0}.", "Spotted enemies at {0}.", "Contacts, {0}." },
            new[] { "Looking at {0}, got multiple targets." }, new[] { "Multiple hostiles at {0}.", "Several hostiles at {0}.", "Got a group at {0}.", "{0} has multiple contacts." },
            new[] { "Eyes on targets, {0}." }, new[] { "Eyes on hostiles, {0}.", "Targets in sight, {0}.", "Got 'em, {0}.", "Eyes on, {0}." },
            new[] { "Enemy Man, 200 meters, front!" }, new[] { "Contact front, two hundred meters.", "Contact, two hundred, front!", "Enemy front, two hundred meters!", "Hostile ahead, two hundred out!" },
            // Control / Command: player down, team wiped
            new[] { "No... Dammit!\nFall back <team=teamf>, we need to regroup!" }, new[] { "Copy, man down.\n{cs}, fall back and regroup.", "Copy man down.\n{cs}, break contact and regroup.", "Dammit.\n{cs}, pull back and reorganize.", "Understood.\n{cs}, fall back to cover and regroup." },
            new[] { "Stand your ground soldiers, we need to finish this fight." }, new[] { "Hold your ground. Finish the job.", "Hold the line. See it through.", "Don't give up ground. Finish it.", "Stay in the fight. Get it done." },
            new[] { "<team=teamf>? Come in <team=teamf>...\nAre you still there?" }, new[] { "{cs}, Badger-6. Come in.\n{cs}, respond.", "{cs}, Badger-6. Radio check.\n{cs}, do you copy?", "{cs}, this is Badger-6.\nAnyone on this net, respond.", "{cs}, come in.\nBadger-6 to {cs}, how copy?" },
            new[] { "TALON? Come in TALON...\nTAAAALOOOOOOOOOON!" }, new[] { "{cs}, Badger-6. Come in.\n{cs}, respond.", "{cs}, Badger-6. Radio check.\n{cs}, do you copy?", "{cs}, this is Badger-6.\nAnyone on this net, respond." },
            new[] { "...\nI should never have sent them in." }, new[] { "...\nRomeo-6 to all units. No response. We've lost them.", "...\nRomeo-6. Mark them as lost.", "...\nRomeo-6 to all units. Net is silent.", "...\nThis is Romeo-6. Mission failed." },
            // Squad: explosives
            new[] { "Explosive planted, get clear!" }, new[] { "Charge set. Get clear.", "Charge is set, move!", "Demo's placed, back off!", "Explosives planted. Clear out." },
            new[] { "Get ready for some fireworks!" }, new[] { "Charges placed. Fire in the hole.", "Charges are live. Fire in the hole!", "Brace, it's going loud.", "Fire in the hole!" },
            new[] { "30 seconds to detonation..." }, new[] { "Thirty seconds on the fuse.", "Thirty seconds.", "Fuse is burning, thirty seconds.", "Thirty seconds to boom." },
            new[] { "Get out of there it's gonna blow!" }, new[] { "Clear the area, it's about to blow!", "Move, it's about to go!", "Get clear, get clear!", "It's gonna blow, back off!" },
            new[] { "Negative, explosives are already planted!" }, new[] { "Negative, charge is already set.", "Negative, charge is already down.", "Already planted. Stand by.", "Negative, demo's already set." },
            // Overwatch: patrols, vehicles, helicopters, roaming squads, flares, the officer
            new[] { "Eyes on enemy patrol heading your way." }, new[] { "Foot patrol heading your way.", "Patrol moving toward you.", "I see a patrol headed for your position.", "Foot mobile, heading your way." },
            new[] { "Lay low, you've got an incoming patrol." }, new[] { "Get low. Patrol inbound on your position.", "Down, down. Patrol coming your way.", "Go quiet, patrol inbound.", "Patrol on approach. Stay low." },
            new[] { "Get to cover, you've got an incoming enemy patrol." }, new[] { "Patrol inbound. Find cover and let them pass.", "Patrol inbound. Get out of sight.", "Find cover, patrol closing on you.", "Get off the open ground, patrol incoming." },
            new[] { "You have an inbound {0}." }, new[] { "{0} inbound on your position.", "{0} moving toward you.", "Inbound {0}, your position.", "{0} closing on you." },
            new[] { "Eyes open, a nearby {0} is patrolling the area." }, new[] { "{0} patrolling near you. Stay out of sight.", "{0} on patrol nearby. Keep your head down.", "I see a {0} sweeping your area.", "{0} working the area near you." },
            new[] { "Stay low, eyes on incoming {0}." }, new[] { "Get low, {0} approaching.", "{0} incoming. Stay down.", "Stay low, {0} on approach.", "{0} coming in. Don't move." },
            new[] { "Heads up, you have an incoming {0}." }, new[] { "Heads up, {0} moving your way.", "Watch out, {0} inbound.", "Heads up, {0} approaching.", "{0} headed your way." },
            new[] { "I'm seeing an inbound {0}. Better stay out of it's search area!" }, new[] { "{0} inbound. Stay clear of its search area.", "{0} inbound and searching. Keep clear.", "{0} sweeping your way. Stay out of its path.", "{0} hunting nearby. Give it room." },
            new[] { "Incoming {0}, looks like it's heading for that flare!" }, new[] { "{0} is heading for that flare. Keep your distance.", "{0} going for the flare. Stay away from it.", "{0} is chasing that flare. Steer clear.", "Flare drew a {0}. Keep your distance." },
            new[] { "The enemy squad at {0} are leaving their posts." }, new[] { "Hostiles at {0} are leaving their posts.", "{0} is emptying out. They're on the move.", "Squad at {0} just left their posts.", "Hostiles at {0} are mobile." },
            new[] { "I see enemy soldier leaving {0}, they are looking for you." }, new[] { "Enemy squad moving out of {0}. They're searching for you.", "They're leaving {0} to hunt you.", "Hostiles out of {0}, searching. Stay hidden.", "Search party out of {0}. They know you're here." },
            new[] { "That flare attracted a nearby patrol." }, new[] { "That flare pulled in a patrol.", "Flare's drawing a patrol.", "Patrol's heading for that flare.", "That flare got a patrol's attention." },
            new[] { "That flare attracted a nearby {0}." }, new[] { "That flare pulled in a {0}.", "Flare's drawing a {0}.", "{0} is heading for that flare.", "That flare got a {0}'s attention." },
            new[] { "Heads up, that flare attracted multiple patrols!" }, new[] { "Heads up, that flare drew multiple patrols.", "Multiple patrols converging on that flare.", "That flare stirred up several patrols. Careful.", "Heads up, patrols closing on the flare." },
            new[] { "That's the target officer." }, new[] { "That's your target. The officer.", "That's your officer.", "Target confirmed. That's the officer.", "Positive ID on the officer." },
            // Squad: objectives done, taking fire
            new[] { "We have secured {0}!" }, new[] { "{0} secured.", "{0} is ours.", "Secured {0}.", "{0} under our control." },
            new[] { "We neutralized the target officer!" }, new[] { "Target officer is down.", "Officer eliminated.", "Target's down. Officer confirmed.", "The officer is done." },
            new[] { "We destroyed the targets at {0}!" }, new[] { "Targets destroyed at {0}.", "Targets at {0} destroyed.", "{0} targets are scrap.", "Took out the targets at {0}." },
            new[] { "We took out the target vehicle!" }, new[] { "Target vehicle destroyed.", "Vehicle's burning. Target destroyed.", "Target vehicle is scrap.", "That vehicle's done." },
            new[] { "We are taking fire!" }, new[] { "Contact! Taking fire!", "We're taking fire!", "Under fire!", "Contact, contact!" },
            new[] { "Man down, man down! We lost {1}!" }, new[] { "Man down! {1} is down!", "{1} is hit! Man down!", "We lost {1}!", "Man down! {1}'s gone!" },
            // Exfil
            new[] { "All objectives completed, requesting Exfil!" }, new[] { "Badger-6, all objectives complete. Requesting exfil.", "Badger-6, objectives complete. Need a ride out.", "Badger-6, we're done here. Request extraction.", "All tasks complete, Badger-6. Send exfil." },
            new[] { "Get to the landing zone at {0}.\nWe have a helicopter inbound." }, new[] { "Copy. Move to LZ {0}.\nDustoff is inbound.", "Good copy. LZ is {0}.\nDustoff is on the way.", "Roger. Head for {0}.\nBird's inbound.", "Copy. Exfil at {0}.\nDustoff spinning up now." },
            new[] { "Airlift is touching down now!" }, new[] { "Dustoff touching down. Get aboard!", "Dustoff on the ground. Load up!", "Wheels down. Move, move!", "Bird is down. Get on!" },
            new[] { "HQ, <team=teamf> is on board. Leaving the danger zone now!" }, new[] { "Badger-6, {cs} is aboard. We're wheels up.", "Badger-6, Dustoff. {cs} is on. Lifting off.", "Badger-6, Dustoff. Package aboard. We're out.", "Dustoff to Badger-6. {cs} loaded, climbing out." },
            new[] { "Excellent work <team=teamf>!" }, new[] { "Good work, {cs}. Bring them home.", "Outstanding work, {cs}.", "Hell of a job, {cs}. Bring them in, Dustoff.", "Copy all. Well done, {cs}." },
            new[] { "Team is on board, returning to base!" }, new[] { "Team is aboard. Returning to base.", "Everyone's aboard. Heading home.", "Team's on. RTB.", "All aboard. Returning to base." },
            new[] { "All objectives completed! We are exfiltrating on foot." }, new[] { "All objectives complete. Exfiltrating on foot.", "Objectives complete. Walking out.", "We're done. Exfiltrating on foot.", "All tasks complete. Moving out on foot." },
            new[] { "HQ copies all. Flawless work <team=teamf>!" }, new[] { "Badger-6 copies all. Clean work, {cs}.", "Badger-6 copies. Textbook, {cs}.", "Copy all. Nobody even saw you, {cs}.", "Badger-6. Flawless. Good work, {cs}." },
            new[] { "Splendid. Maybe I should give you a promotion..." }, new[] { "Acknowledged. Fine work. Return to base.", "Copy. Remind me to put you in for a medal.", "Fine work. Drinks are on Badger-6.", "Acknowledged. Outstanding. Come on home." },
        };
    }
}
