// Heat 5's career has no schedule of its own: it races each series' Regulation season (CareerSeasonDefinition.cup / xfinity /
// truckRegulation, also in the league's season list, so Championship's standard season too). A slot.txt line
// "career_replaces = <track id>" (or "career_replaces.<Cup|Xfinity17|Truck17> = ...", several ids comma-separated, "none" = off) swaps
// every race at that track in the league's stock seasons for the slot track's first race (its event with the lowest sort value).
// Nothing is saved: removing the line or the track gives the stock season back. The race count stays the same, so careers / seasons in
// progress keep their event order.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

using HarmonyLib;
using MGI;

namespace H5TrackExtras
{
	public static class CareerSwap
	{
		private static readonly Set<int> s_done = new Set<int>();
		private static readonly Set<object> s_seasons = new Set<object>();

		// the slot track's race for one series: event id '<series>_...' at that track, lowest sort value (its first race)
		private static IEventInfo FirstRace(IEnumerable evs, string trackId, string key)
		{
			IEventInfo best = null; int bsv = int.MaxValue;
			foreach (object o in evs)
			{
				IEventInfo e = o as IEventInfo;
				if (e == null || e.track == null || e.track.resourceId != trackId)
				{
					continue;
				}
				if (!((IIdResourceType<EventId>)e).id.ToString().StartsWith(key + "_"))
				{
					continue;
				}
				int sv = e.sortValue;
				if (sv < bsv)
				{
					bsv = sv; best = e;
				}
			}
			return best;
		}

		public static void Install(Harmony h)
		{
			int n = 0;
			foreach (string name in new string[] { "MGI.ILeagueDataProvider.get_seasonList", "MGI.ILeagueDataProvider.get_careerSeasonDefinition" })
			{
				MethodInfo m = AccessTools.Method(typeof(LeagueDataStore), name);
				if (m != null)
				{
					h.Patch(m, new HarmonyMethod(typeof(CareerSwap), "Before"));
					n++;
				}
			}
			Entrypoint.Log("career swap: hooked " + n + " (slot.txt career_replaces puts an added track into the stock seasons / career)");
		}

		private static string LeagueKey(LeagueType lt)
		{
			switch (lt)
			{
				case LeagueType.CUP: return "Cup";
				case LeagueType.XFINITY: return "Xfinity17";
				case LeagueType.TRUCK: return "Truck17";
				default: return lt.ToString();
			}
		}

		private static void Before(LeagueDataStore __instance)
		{
			try
			{
				if (__instance == null || !s_done.Add(__instance.GetInstanceID()))
				{
					return;
				}
				ILeagueDataProvider p = __instance;
				IEnumerable evs = p.eventList as IEnumerable;
				IEnumerable seasons = p.seasonList as IEnumerable;
				if (evs == null || seasons == null)
				{
					s_done.Remove(__instance.GetInstanceID());   // not loaded yet: try again on the next call
					return;
				}
				List<ISeasonInfo> all = new List<ISeasonInfo>();
				foreach (object o in seasons)
				{
					if (o is ISeasonInfo)
					{
						all.Add((ISeasonInfo)o);
					}
				}
				object csd = p.careerSeasonDefinition;
				if (csd != null)
				{
					foreach (FieldInfo f in csd.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
					{
						ISeasonInfo si = f.GetValue(csd) as ISeasonInfo;
						if (si != null && !all.Contains(si))
						{
							all.Add(si);
						}
					}
				}
				if (all.Count == 0)
				{
					s_done.Remove(__instance.GetInstanceID());   // not filled yet
					return;
				}
				// the stores share one season / event list (each store sees every series' seasons): every season is handled once, by its own series
				Dictionary<string, List<string>> log = new Dictionary<string, List<string>>();
				foreach (ISeasonInfo si in all)
				{
					if (s_seasons.Contains(si))
					{
						continue;
					}
					bool waiting = false;   // a slot wants this series but this store has no race of it: another store will
					string key = LeagueKey(si.leagueType);
					List<SeasonEvent> list = si.seasonEventList;
					if (list == null)
					{
						continue;
					}
					foreach (Tracks.Slot slot in Tracks.Slots())
					{
						string v = slot.L("career_replaces", key);
						if (string.IsNullOrEmpty(slot.S("id")) || v == null || v.Trim().Length == 0 || v.Trim().ToLowerInvariant() == "none")
						{
							continue;
						}
						IEventInfo mine = FirstRace(evs, slot.S("id"), key);
						if (mine == null)
						{
							waiting = true;
							continue;
						}
						Set<string> targets = new Set<string>(StringComparer.OrdinalIgnoreCase);
						foreach (string t in v.Split(','))
						{
							if (t.Trim().Length > 0) targets.Add(t.Trim());
						}
						for (int i = 0; i < list.Count; i++)
						{
							IEventInfo e = list[i] == null ? null : list[i].eventInfo;
							if (e != null && e.track != null && e.track.resourceId != null && targets.Contains(e.track.resourceId))
							{
								list[i].eventInfo = mine;
								string lk = e.track.resourceId + " -> " + ((IIdResourceType<EventId>)mine).id;
								if (!log.ContainsKey(lk)) log[lk] = new List<string>();
								log[lk].Add(((IIdResourceType<SeasonId>)si).id + " #" + (i + 1));
							}
						}
					}
					if (!waiting)
					{
						s_seasons.Add(si);
					}
				}
				foreach (KeyValuePair<string, List<string>> kv in log)
				{
					Entrypoint.Log("career swap: " + kv.Key + ": " + kv.Value.Count + " race(s) (" + string.Join(", ", kv.Value.ToArray()) + ")");
				}
			}
			catch (Exception ex)
			{
				Entrypoint.Log("career swap failed: " + ex.Message);
			}
		}
	}
}
