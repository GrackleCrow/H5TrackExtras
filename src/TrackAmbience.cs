// Ambience for add-on tracks. <slot>_ui/ambience.txt -> MGICrowdSoundController (grandstand crowd along lines),
// MGIAmbientTrackAudioPlayer (pit road / stands loops at their positions) and MGICustomCollisionSound on rigid-body cones, added when
// that slot's scene loads for its own event (stock tracks with the same scene name are left alone). Both components start in Start(),
// so their fields are set right after AddComponent.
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
	public static class TrackAmbience
	{
		private static bool s_on;

		public static void Install()
		{
			if (s_on)
			{
				return;
			}
			s_on = true;
			SceneManager.sceneLoaded += OnLoaded;
			Entrypoint.Log("track ambience: installed");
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

		private static void OnLoaded(Scene sc, LoadSceneMode mode)
		{
			try
			{
				string cur = CurrentTrack();
				if (string.IsNullOrEmpty(cur))
				{
					return;
				}
				foreach (Tracks.Slot slot in Tracks.Slots())
				{
					string scene = slot.S("scene");
					if (slot.S("id") != cur || scene == null || !string.Equals(scene, sc.name, StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
					if (string.IsNullOrEmpty(slot.dir)) return;
					string f = Path.Combine(slot.dir, "ambience.txt");
					if (File.Exists(f))
					{
						Build(sc, f, cur);
					}
					return;
				}
			}
			catch (Exception ex)
			{
				Entrypoint.Log("track ambience failed: " + ex);
			}
		}

		private static float[] Floats(string s)
		{
			string[] p = s.Trim().Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
			float[] v = new float[p.Length];
			for (int i = 0; i < p.Length; i++)
			{
				v[i] = float.Parse(p[i], CultureInfo.InvariantCulture);
			}
			return v;
		}

		private static void Build(Scene sc, string file, string id)
		{
			GameObject root = new GameObject("H5TL_TrackAmbience");
			SceneManager.MoveGameObjectToScene(root, sc);
			int crowd = 0, amb = 0, cones = 0;
			foreach (string raw in File.ReadAllLines(file))
			{
				string line = raw.Trim();
				if (line.Length == 0 || line.StartsWith("#"))
				{
					continue;
				}
				int eq = line.IndexOf('=');
				if (eq < 0)
				{
					continue;
				}
				string key = line.Substring(0, eq).Trim();
				string[] p = line.Substring(eq + 1).Split('|');
				try
				{
					if (key == "crowd" && p.Length >= 5)
					{
						crowd += AddCrowd(root, p[0].Trim(), int.Parse(p[1].Trim()), Floats(p[2]), Floats(p[3]), p[4]);
					}
					else if (key == "ambient" && p.Length >= 6)
					{
						amb += AddAmbient(root, p[0].Trim(), p[1].Trim(), Floats(p[2]), p[3].Trim() == "1", int.Parse(p[4].Trim()), p[5].Trim().StartsWith("1"));
					}
					else if (key == "cone_sounds" && p[0].Trim().StartsWith("1"))
					{
						cones += AddConeSounds(sc);
					}
				}
				catch (Exception ex)
				{
					Entrypoint.Log("track ambience: line skipped (" + ex.Message + "): " + line);
				}
			}
			Entrypoint.Log("track ambience: " + id + " - " + crowd + " crowd, " + amb + " ambient sources, " + cones + " cone sounds");
		}

		private static int AddCrowd(GameObject root, string name, int size, float[] pos, float[] rot, string segs)
		{
			Type t = AccessTools.TypeByName("MGICrowdSoundController");
			if (t == null)
			{
				return 0;
			}
			if (pos.Length < 3 || rot.Length < 4) throw new FormatException("needs x y z | qx qy qz qw");   // before a half-set component exists
			GameObject go = new GameObject(name);
			go.transform.SetParent(root.transform, false);
			go.transform.position = new Vector3(pos[0], pos[1], pos[2]);
			go.transform.rotation = new Quaternion(rot[0], rot[1], rot[2], rot[3]);
			Component c = go.AddComponent(t);
			FieldInfo fs = AccessTools.Field(t, "m_crowd_size");
			fs.SetValue(c, Enum.ToObject(fs.FieldType, size));
			FieldInfo fl = AccessTools.Field(t, "lines");
			Type segT = fl.FieldType.GetGenericArguments()[0];
			IList list = (IList)Activator.CreateInstance(fl.FieldType);
			foreach (string s in segs.Split(';'))
			{
				float[] v = Floats(s);
				if (v.Length < 6)
				{
					continue;
				}
				// LineSegment has no parameterless constructor -> an uninitialised
				// instance, then its two end points
				object seg = segT.GetConstructor(Type.EmptyTypes) != null ? Activator.CreateInstance(segT)
					: System.Runtime.Serialization.FormatterServices.GetUninitializedObject(segT);
				AccessTools.Field(segT, "m_a").SetValue(seg, new Vector3(v[0], v[1], v[2]));
				AccessTools.Field(segT, "m_b").SetValue(seg, new Vector3(v[3], v[4], v[5]));
				list.Add(seg);
			}
			fl.SetValue(c, list);
			return 1;
		}

		private static int AddAmbient(GameObject root, string name, string ev, float[] pos, bool cutscene, int cutsceneType, bool raceday)
		{
			Type t = AccessTools.TypeByName("MGIAmbientTrackAudioPlayer");
			if (t == null)
			{
				return 0;
			}
			if (pos.Length < 3) throw new FormatException("needs x y z");
			GameObject go = new GameObject(name);
			go.transform.SetParent(root.transform, false);
			go.transform.position = new Vector3(pos[0], pos[1], pos[2]);
			Component c = go.AddComponent(t);
			t.GetField("audioEvent").SetValue(c, ev);
			t.GetField("isCutsceneAudio").SetValue(c, cutscene);
			FieldInfo fc = t.GetField("cutsceneType");
			fc.SetValue(c, Enum.ToObject(fc.FieldType, cutsceneType));
			t.GetField("activeAtRaceday").SetValue(c, raceday);
			return 1;
		}

		private static int AddConeSounds(Scene sc)
		{
			Type t = AccessTools.TypeByName("MGICustomCollisionSound");
			if (t == null)
			{
				return 0;
			}
			int n = 0;
			foreach (GameObject g in sc.GetRootGameObjects())
			{
				foreach (Rigidbody rb in g.GetComponentsInChildren<Rigidbody>(true))
				{
					if (rb.name.StartsWith("CONE", StringComparison.OrdinalIgnoreCase) && rb.GetComponent(t) == null)
					{
						rb.gameObject.AddComponent(t);
						n++;
					}
				}
			}
			return n;
		}
	}
}
