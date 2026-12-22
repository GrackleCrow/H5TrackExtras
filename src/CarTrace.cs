// For track makers, OFF unless <game>\H5TrackLoader\car_trace.txt exists. Its first line is "<track id> <x> <z> <radius>": while that
// track runs, every car inside that circle is written 10 times a second to H5TrackLoader\car_trace.csv
// (time, car, player 0/1, x, y, z, heading). Do not ship a track with the marker file.
// 2026-12-22 (owner: "Log Watkins Glen"): a stock track too - "<track id> <x> <z> <radius> <scene>" (a fifth word, the track's scene name, as the
// log line "car trace: track ... scene ..." shows it). Each scene load of a track that is not traced writes that line once, to find both names.
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace H5TrackExtras
{
	public static class CarTrace
	{
		public static void Install()
		{
			if (!File.Exists(Marker())) return;
			SceneManager.sceneLoaded += OnLoaded;
			Entrypoint.Log("car trace: on (car_trace.txt found)");
		}

		private static string Marker()
		{
			return Path.Combine(Path.GetDirectoryName(Entrypoint.LogPath()), "car_trace.txt");
		}

		private static string s_lastSeen;

		private static bool Num(string s, out float v) { return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v); }

		private static void OnLoaded(Scene sc, LoadSceneMode mode)
		{
			try
			{
				string[] rows = File.ReadAllLines(Marker());
				string[] p = rows.Length == 0 ? new string[0] : rows[0].Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
				float x = 0, z = 0, r = 0;
				if (p.Length < 4 || !Num(p[1], out x) || !Num(p[2], out z) || !Num(p[3], out r))
				{
					Entrypoint.Log("car trace: the first line of car_trace.txt must be <track id> <x> <z> <radius> [scene, for a stock track]");
					return;
				}
				MGIOptionsHub hub = MGIOptionsHub.GetGlobal();
				IEventInfo ev = hub == null ? null : hub.GetEventInfo();             // none yet in the menus
				if (ev == null || ev.track == null) return;
				string id = ev.track.resourceId;
				bool ours = false;
				if (string.Equals(id, p[0], StringComparison.OrdinalIgnoreCase))
				{
					foreach (Tracks.Slot slot in Tracks.Slots())
						if (slot.S("id") == id && string.Equals(slot.S("scene"), sc.name, StringComparison.OrdinalIgnoreCase)) ours = true;
					if (p.Length >= 5 && string.Equals(p[4], sc.name, StringComparison.OrdinalIgnoreCase)) ours = true;   // a stock track
				}
				if (!ours)
				{
					string seen = "car trace: track " + id + " scene " + sc.name + " - not traced";
					if (seen != s_lastSeen) { s_lastSeen = seen; Entrypoint.Log(seen); }
					return;
				}
				s_lastSeen = null;
				Entrypoint.Log("car trace: tracing " + id + " (scene " + sc.name + ")");
				GameObject go = new GameObject("H5TE_CarTrace");
				SceneManager.MoveGameObjectToScene(go, sc);
				CarTraceWriter w = go.AddComponent<CarTraceWriter>();
				w.x = x;
				w.z = z;
				w.r = r;
				w.file = Path.ChangeExtension(Marker(), ".csv");
			}
			catch (Exception ex)
			{
				Entrypoint.Log("car trace failed: " + ex.Message);
			}
		}
	}

	public class CarTraceWriter : MonoBehaviour
	{
		public float x, z, r;
		public string file;
		private StreamWriter m_out;
		private float m_next;
		private int m_lines;
		private static readonly FieldInfo s_rco = AccessTools.Field(typeof(MGIPhysXProvider), "m_rco");
		private static readonly FieldInfo s_gm = AccessTools.Field(typeof(MGIPhysXProvider), "m_gm");

		private void LateUpdate()
		{
			if (Time.time < m_next || m_lines > 400000) return;
			m_next = Time.time + 0.1f;
			try
			{
				MGIPhysXProvider px = MGIPhysXProvider.GetGlobal();
				IList cars = px == null ? null : s_rco.GetValue(px) as IList;
				if (cars == null) return;
				MGIGameMaster gm = s_gm.GetValue(px) as MGIGameMaster;
				for (int i = 0; i < cars.Count; i++)
				{
					Transform t = cars[i] == null ? null : px.GetCarTransform(i);
					if (t == null) continue;
					Vector3 q = t.position;
					if ((q.x - x) * (q.x - x) + (q.z - z) * (q.z - z) > r * r) continue;
					if (m_out == null)
					{
						m_out = new StreamWriter(file, true) { AutoFlush = true };   // rows survive a crash
						m_out.WriteLine("# " + DateTime.Now.ToString("s"));
						Entrypoint.Log("car trace: writing " + Path.GetFileName(file));
					}
					bool me = gm != null && gm.IsPlayerCar(i);
					m_out.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0:F1},{1},{2},{3:F2},{4:F2},{5:F2},{6:F1}", Time.time, i, me ? 1 : 0, q.x, q.y, q.z, t.eulerAngles.y));
					m_lines++;
				}
			}
			catch (Exception ex)
			{
				Entrypoint.Log("car trace stopped: " + ex.Message);
				enabled = false;
			}
		}

		private void OnDestroy()
		{
			if (m_out != null) m_out.Close();
			m_out = null;
		}
	}
}
