using System;

// Automatically advances US/UM from power-on past the title / White7 screen
// and the verified Continue card into the playable overworld map.
// Never sends blind inputs on unrecognized dialogs or corrupted saves.
static class Boot7 {
    internal static bool AutoEnterMap(Engine e, Func<bool> stop, Action<string> progress) {
        if (e == null || e.Core == null || e.Save == null || (e.Version != 2 && e.Version != 3)) return false;
        var pilot = e.Core.PilotWindow;
        bool locked = false;
        try {
            if (pilot != null) { pilot.Lock(true); locked = true; }
            int presses = 0, nextCheck = 30, nextPress = 120;
            bool enteredOverworld = false;
            for (int tick = 0; tick < 3000 && !stop() && !e.Exit; ) {
                if (pilot != null && pilot.Ended) return false;
                bool capture = (tick >= nextCheck);
                e.Core.Step(0, capture);
                tick++;
                if (capture) {
                    nextCheck = tick + 30;
                    var frame = e.Core.Frame;
                    if (progress != null && tick % 120 < 30)
                        progress("正在自动进入游戏地图…  " + tick + " 帧");

                    if (FieldHunt7.OnMap(frame)) {
                        try {
                            var raw = MainRng.Unpack(e.Core.Snapshot());
                            var rng = MainRng.FromImage(raw);
                            var p = Field7.Player(raw, rng, e.Version);
                            string why;
                            if (p != null && p.Id == e.Save.Id && p.OT == e.Save.OT &&
                                (e.Save.Count == 0 || (p.Count >= 1 && FieldHunt7.CanWalkInRam(raw, rng, e.Version, out why)))) {
                                enteredOverworld = true;
                                break;
                            }
                        } catch (InvalidOperationException) { }
                          catch (System.IO.IOException) { }
                    }

                    if (tick >= nextPress && presses < 18) {
                        if (FieldHunt7.AtBattle(frame)) break;
                        for (int k = 0; k < 8 && !stop() && !e.Exit; k++) {
                            e.Core.Step(256, k == 7); // A button
                            tick++;
                        }
                        presses++;
                        nextPress = tick + 90;
                    }
                }
            }
            if (enteredOverworld) {
                for (int k = 0; k < 12 && !stop() && !e.Exit; k++) e.Core.Step(0, k == 11);
            }
            return enteredOverworld;
        } finally {
            e.Clear();
            if (locked && pilot != null) {
                try { pilot.Lock(false); } catch (Exception) { }
            }
        }
    }
}
