using UnityEngine;

namespace LogicLab
{
    /// <summary>
    /// Little goals that pop up as you play. Progress is stored in PlayerPrefs.
    /// Add your own by appending to <see cref="All"/> and calling <see cref="Unlock"/> somewhere.
    /// </summary>
    public static class Achievements
    {
        public class Info
        {
            public string Id, Title, Description;
            public Info(string id, string title, string description) { Id = id; Title = title; Description = description; }
        }

        public static readonly Info[] All =
        {
            new Info("first_gate", "First Spark", "Place your first logic gate."),
            new Info("light", "Let There Be Light", "Light up a lamp."),
            new Info("wires25", "Cable Guy", "Connect 25 wires (all time)."),
            new Info("every_gate", "Collector", "Place every type of gate at least once."),
            new Info("loop", "Loop-de-Loop", "Wire a feedback loop: a signal that comes back to where it started."),
            new Info("big_build", "Megastructure", "Have 50 parts on the board at once."),
            new Info("maestro", "Maestro", "Make buzzers beep 30 times (all time)."),
            new Info("hex_f", "Full House", "Show F (all four bits ON) on a display."),
            new Info("undo", "Time Traveller", "Undo a mistake with Ctrl+Z."),
            new Info("overclock", "Overclocked", "Run the simulation at 8x speed."),
            new Info("save", "Safe Keeping", "Save a circuit to a slot."),
            new Info("all_slots", "Archivist", "Fill all five save slots."),
            new Info("solve1", "Puzzle Solver", "Solve your first challenge."),
            new Info("solve6", "Halfway There", "Solve 6 challenges."),
            new Info("solve_all", "Logic Master", "Solve every challenge."),
            new Info("remember", "Total Recall", "Place a TOGGLE or MEMORY: a part that remembers."),
            new Info("count_all", "Counting Sheep", "Show every digit from 0 to F on displays (in one go)."),
            new Info("par5", "Perfectionist", "Match par (the fewest parts) on 5 challenges."),
            new Info("chip_made", "Modular Thinking", "Turn a circuit into your own chip."),
            new Info("chip_nest", "Chips All the Way Down", "Place a chip that has another chip inside it."),
            new Info("hello_world", "Hello, World", "Solve your first programming puzzle on the computer."),
            new Info("computer", "Computer Scientist", "Solve every programming puzzle."),
            new Info("gotcha", "Gotcha!", "Make the two dots on a SCREEN touch."),
            new Info("streak5", "On a Roll", "Solve 5 endless puzzles in a row."),
        };

        public static bool IsUnlocked(string id) => PlayerPrefs.GetInt("ach_" + id, 0) == 1;

        public static int UnlockedCount
        {
            get
            {
                int n = 0;
                foreach (var a in All) if (IsUnlocked(a.Id)) n++;
                return n;
            }
        }

        public static void Unlock(string id)
        {
            if (IsUnlocked(id)) return;
            Info info = null;
            foreach (var a in All) if (a.Id == id) info = a;
            if (info == null) return;
            PlayerPrefs.SetInt("ach_" + id, 1);
            PlayerPrefs.Save();
            Sfx.Play("achievement", 0.55f);
            GameManager.I?.Hud?.ShowAchievement(info);
        }

        // ---------------------------------------------------------------- tracked counters

        public static void OnPartPlaced(PartType type, int partsOnBoard)
        {
            if (PartInfo.IsGate(type))
            {
                Unlock("first_gate");
                int mask = PlayerPrefs.GetInt("ach_gate_mask", 0) | (1 << (int)type);
                PlayerPrefs.SetInt("ach_gate_mask", mask);
                bool all = true;
                foreach (var g in PartInfo.Gates) if ((mask & (1 << (int)g)) == 0) all = false;
                if (all) Unlock("every_gate");
            }
            if (PartInfo.IsMemory(type)) Unlock("remember");
            if (partsOnBoard >= 50) Unlock("big_build");
        }

        public static void OnChipPlaced(ChipDef def)
        {
            if (def != null && Chips.HasChipInside(def)) Unlock("chip_nest");
        }

        public static void OnProgramSolved()
        {
            Unlock("hello_world");
            if (ProgramPuzzle.SolvedCount >= ProgramPuzzle.All.Length) Unlock("computer");
        }

        public static void OnWireConnected()
        {
            int n = PlayerPrefs.GetInt("ach_wires", 0) + 1;
            PlayerPrefs.SetInt("ach_wires", n);
            if (n >= 25) Unlock("wires25");
        }

        /// <summary>Set by the simulation when two SCREEN dots meet; checked by <see cref="Poll"/>.</summary>
        public static bool DotsTouched;

        static int _pendingBeeps;
        static int _digitsSeen; // one bit per hex digit shown this session

        /// <summary>Called from the simulation; counted up and flushed by <see cref="Poll"/>.</summary>
        public static void AddBeep() => _pendingBeeps++;

        /// <summary>Checks board-state goals. Called a few times a second.</summary>
        public static void Poll(Circuit c)
        {
            if (_pendingBeeps > 0)
            {
                int n = PlayerPrefs.GetInt("ach_beeps", 0) + _pendingBeeps;
                _pendingBeeps = 0;
                PlayerPrefs.SetInt("ach_beeps", n);
                if (n >= 30) Unlock("maestro");
            }
            if (DotsTouched) { DotsTouched = false; Unlock("gotcha"); }
            foreach (var p in c.Parts)
            {
                if (p.LampLit) Unlock("light");
                int v = p.DisplayValue;
                if (v == 15) Unlock("hex_f");
                if (v >= 0) _digitsSeen |= 1 << v;
            }
            if (_digitsSeen == 0xFFFF) Unlock("count_all");
        }

        public static void OnChallengeSolved()
        {
            int solved = 0, perfect = 0;
            foreach (var ch in Challenges.All)
            {
                if (ch.Solved) solved++;
                if (ch.Perfect) perfect++;
            }
            if (perfect >= 5) Unlock("par5");
            if (solved >= 1) Unlock("solve1");
            if (solved >= 6) Unlock("solve6");
            if (solved >= Challenges.All.Length) Unlock("solve_all");
        }

        public static void OnSaved()
        {
            Unlock("save");
            bool all = true;
            for (int i = 0; i < SaveSystem.SlotCount; i++)
                if (!System.IO.File.Exists(SaveSystem.SlotPath(i))) all = false;
            if (all) Unlock("all_slots");
        }
    }
}
