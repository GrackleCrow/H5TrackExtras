// slot.txt lines "ai.<field> = <value>" change that field of the game's AI table (D2DConvertedDataWarehouse.AI) at that add-on track.
// An added track is built on a stock track's scene and keeps that scene's TweakAI values, which can put the AI in the pit wall.
// Postfix on MGIProviderManager.adjust_ai_settings, which runs right after TweakAI and before the table is handed on.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;

namespace H5TrackExtras
{
	public static class AiOverrides
	{
		private static string s_lastLog;

		public static void Install(Harmony h)
		{
			MethodInfo m = AccessTools.Method(typeof(MGIProviderManager), "adjust_ai_settings");
			if (m == null)
			{
				Entrypoint.Log("ai settings: MGIProviderManager.adjust_ai_settings not found - not hooked");
				return;
			}
			h.Patch(m, null, new HarmonyMethod(typeof(AiOverrides), "After"));
			Entrypoint.Log("ai settings: hooked (slot.txt ai.<field> sets that AI value at that track)");
		}

		private static void After(object __0)
		{
			try
			{
				if (__0 == null) return;
				MGIOptionsHub hub = MGIOptionsHub.GetGlobal();
				IEventInfo ev = hub == null ? null : hub.GetEventInfo();
				if (ev == null || ev.track == null) return;
				string cur = ev.track.resourceId;
				if (string.IsNullOrEmpty(cur)) return;                       // a slot without an id must not match
				foreach (Tracks.Slot slot in Tracks.Slots())
				{
					if (slot.S("id") != cur) continue;
					List<string> done = new List<string>();
					foreach (KeyValuePair<string, string> e in slot.kv)
					{
						if (!e.Key.StartsWith("ai.", StringComparison.Ordinal)) continue;
						string name = e.Key.Substring(3).Trim(), v = (e.Value ?? "").Trim();
						FieldInfo f = __0.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
						object val = f == null ? null : Parse(f.FieldType, v);
						if (val == null)
						{
							done.Add(name + (f == null ? " UNKNOWN" : " BAD VALUE '" + v + "'"));
							continue;
						}
						object old = f.GetValue(__0);
						f.SetValue(__0, val);
						done.Add(name + " " + Convert.ToString(old, CultureInfo.InvariantCulture) + " -> " + Convert.ToString(val, CultureInfo.InvariantCulture));
					}
					string msg = "ai settings: " + cur + ": " + string.Join(", ", done.ToArray());
					if (done.Count > 0 && msg != s_lastLog)
					{
						s_lastLog = msg;
						Entrypoint.Log(msg);
					}
					break;
				}
			}
			catch (Exception ex)
			{
				Entrypoint.Log("ai settings failed (the track's own values stay): " + ex.Message);
			}
		}

		// null = not readable; one bad line never stops the others
		private static object Parse(Type t, string v)
		{
			if (t == typeof(float))
			{
				float x;
				return float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out x) && !float.IsNaN(x) && !float.IsInfinity(x) ? (object)x : null;
			}
			if (t == typeof(int))
			{
				int x;
				return int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out x) ? (object)x : null;
			}
			if (t == typeof(bool))
			{
				string b = v.ToLowerInvariant();
				if (b == "1" || b == "true") return true;
				if (b == "0" || b == "false") return false;
			}
			return null;
		}
	}
}
