// A slot.txt line "max_cars = N" caps the field at that add-on track to N cars. Heat 5 gives car i pit stall
// (i + 1) % racing_car_count (CarList.set_deterministic_pitstalls), so a track with N pit stalls cannot take a bigger field: the extra
// cars index past the stall list. Every car list goes through CarList.SetParticipants; this prefix drops AI cars from the end of the
// list (never the player, a network car or the pace car) until N are left.
// Off in multiplayer and at every track without max_cars.
using System;
using System.Collections.Generic;
using HarmonyLib;

namespace H5TrackExtras
{
	public static class FieldCap
	{
		private static string s_lastLog;

		public static void Install(Harmony h)
		{
			var m = AccessTools.Method(typeof(CarList), "SetParticipants", new Type[] { typeof(List<CarEntry>) });   // exact overload
			if (m == null)
			{
				Entrypoint.Log("field cap: CarList.SetParticipants(List<CarEntry>) not found - not hooked");
				return;
			}
			h.Patch(m, new HarmonyMethod(typeof(FieldCap), "Before"));
			Entrypoint.Log("field cap: hooked (slot.txt max_cars caps the field at that track)");
		}

		private static string CurrentTrack()
		{
			try
			{
				MGIOptionsHub hub = MGIOptionsHub.GetGlobal();
				IEventInfo ev = hub == null ? null : hub.GetEventInfo();
				return (ev == null || ev.track == null) ? null : ev.track.resourceId;
			}
			catch
			{
				return null;
			}
		}

		// a new, shorter list replaces the argument: the caller's list may be a reused roster
		private static void Before(ref List<CarEntry> __0)
		{
			try
			{
				List<CarEntry> l = __0;
				if (l == null) return;
				string cur = CurrentTrack();
				if (string.IsNullOrEmpty(cur)) return;
				int max = 0;
				foreach (Tracks.Slot slot in Tracks.Slots())
				{
					if (slot.S("id") != cur) continue;
					int n;
					if (int.TryParse((slot.S("max_cars") ?? "").Trim(), out n)) max = n;
					break;
				}
				if (max <= 0) return;
				if (MGIOptionsHub.IsMultiplayer()) return;                    // also before the first network car is in the list
				int racing = 0;                                              // the pace car / empty entries do not count
				foreach (CarEntry e in l)
				{
					if (e != null && e.IsNetCar()) return;
					if (e != null && !e.IsPaceCar()) racing++;
				}
				if (racing <= max) return;
				int drop = racing - max, before = racing;
				bool[] gone = new bool[l.Count];
				for (int i = l.Count - 1; i >= 0 && drop > 0; i--)
				{
					CarEntry e = l[i];
					if (e == null || e.IsPlayerCar() || e.IsPaceCar()) continue;
					gone[i] = true; drop--;
				}
				List<CarEntry> kept = new List<CarEntry>(l.Count);
				for (int i = 0; i < l.Count; i++)
				{
					if (!gone[i]) kept.Add(l[i]);
				}
				__0 = kept;
				int after = before - (racing - max - drop);
				string msg = "field cap: " + cur + " " + before + " -> " + after + " racing cars (max_cars " + max + ")" + (drop > 0 ? " - WARNING: only player cars left to drop" : "");
				if (msg != s_lastLog)
				{
					s_lastLog = msg;
					Entrypoint.Log(msg);
				}
			}
			catch (Exception ex)
			{
				Entrypoint.Log("field cap failed (field left as it was): " + ex.Message);
			}
		}
	}
}
