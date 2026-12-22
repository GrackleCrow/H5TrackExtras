// A slot.txt line "top_gear = N" multiplies the top gear ratio of every car (player and AI) at that add-on track; 0.85 = 18 % more speed
// at the rev limiter. An added track runs with its donor track's setups: road course gearing puts a Cup car on the limiter at 188 mph,
// and holding it there on a long straight breaks the engine. The lower gears stay, so nothing changes out of slow corners.
// Works on top of the setup from the garage; the garage screen still shows the unchanged ratio.
// Off at every track without the line.
using System;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using NHostData;

namespace H5TrackExtras
{
	public static class TopGear
	{
		private static string s_lastLog;
		private static bool s_failed;
		[ThreadStatic] private static int t_depth;

		public static void Install(Harmony h)
		{
			MethodInfo m = AccessTools.Method(typeof(CarDataProvider), "NHostData.ICarDataProvider.GetSetupByCarNumber") ?? AccessTools.Method(typeof(CarDataProvider), "GetSetupByCarNumber");
			if (m == null)
			{
				Entrypoint.Log("top gear: CarDataProvider.GetSetupByCarNumber not found - not hooked");
				return;
			}
			// last: after mods that replace the gears. The finalizer also runs when another mod's hook throws, so the depth always comes back.
			HarmonyMethod post = new HarmonyMethod(typeof(TopGear), "After");
			post.priority = Priority.Last;
			HarmonyMethod pre = new HarmonyMethod(typeof(TopGear), "Before");
			pre.priority = Priority.First;
			h.Patch(m, pre, post, null, new HarmonyMethod(typeof(TopGear), "Done"));
			Entrypoint.Log("top gear: hooked (slot.txt top_gear lengthens the top gear at that track)");
		}

		// another mod's postfix may ask for a second car's setup and use it for this car: only the outermost call is changed, once
		private static void Before(out bool __state) { __state = true; t_depth++; }

		private static void Done(bool __state) { if (__state && t_depth > 0) t_depth--; }

		private static void After(ref GarageSetup __0, int __1, bool __state)
		{
			if (!__state || t_depth > 1) return;                          // __state false: another mod skipped Before
			try
			{
				MGIOptionsHub hub = MGIOptionsHub.GetGlobal();
				IEventInfo ev = hub == null ? null : hub.GetEventInfo();
				string cur = ev == null || ev.track == null ? null : ev.track.resourceId;
				if (string.IsNullOrEmpty(cur)) return;
				foreach (Tracks.Slot slot in Tracks.Slots())
				{
					if (slot.S("id") != cur) continue;
					string t = (slot.S("top_gear") ?? "").Trim();
					if (t.Length == 0) return;
					float x;
					if (!float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out x) || !(x >= 0.5f && x <= 1.5f))
					{
						Say("top gear: " + cur + ": '" + t + "' is not a number from 0.5 to 1.5 - gears unchanged");
						return;
					}
					float[] g = new float[] { __0.gearbox_0, __0.gearbox_1, __0.gearbox_2, __0.gearbox_3, __0.gearbox_4, __0.gearbox_5, __0.gearbox_6 };
					int top = Top(g);
					if (top < 0)
					{
						Say("top gear: " + cur + ": no usable gears in the setup - unchanged");
						return;
					}
					float old = g[top], now = old * x;
					// a gear never gets shorter than the one below it, whatever the line says
					if (top > 0 && now > g[top - 1]) now = g[top - 1];
					for (int i = top; i < 7 && g[i] == old; i++) g[i] = now;     // mods with fewer gears repeat the top one in the unused places
					__0.gearbox_0 = g[0]; __0.gearbox_1 = g[1]; __0.gearbox_2 = g[2]; __0.gearbox_3 = g[3];
					__0.gearbox_4 = g[4]; __0.gearbox_5 = g[5]; __0.gearbox_6 = g[6];
					if (__1 == 0) Say("top gear: " + cur + " car " + __1 + ": gear " + (top + 1) + " " + F(old) + " -> " + F(now) + " (final drive " + F(__0.rear_end_ratio) + ")");
					return;
				}
			}
			catch (Exception ex)
			{
				if (!s_failed) Entrypoint.Log("top gear failed (gears unchanged): " + ex.Message);
				s_failed = true;
			}
		}

		// A setup has seven places; the ones after the last real gear hold left-overs (Heat 5's 4-speed: 2.8 1.8 1.3 1.0 | 0.6 0.2 0.5,
		// the 5-speed: 3.1 2.1 1.7 1.4 1.1 | 0.2 0.5). Real gears fall towards about 1:1, so the last one that is still 0.85 or more is the top.
		private static int Top(float[] g)
		{
			int top = -1;
			for (int i = 0; i < g.Length; i++)
			{
				if (!(g[i] >= 0.85f) || (i > 0 && !(g[i] < g[i - 1]))) break;
				top = i;
			}
			return top;
		}

		private static string F(float v) { return v.ToString("0.000", CultureInfo.InvariantCulture); }

		private static void Say(string msg)
		{
			if (msg == s_lastLog) return;
			s_lastLog = msg;
			Entrypoint.Log(msg);
		}
	}
}
