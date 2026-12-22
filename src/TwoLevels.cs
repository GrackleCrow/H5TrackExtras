// A slot.txt line "two_levels = 1" is for a track that crosses over itself. The game finds the ground under a tire with a ray straight
// down from 100 m up and takes the first surface: below a bridge with a drivable deck that is the deck, so the car is thrown up to it.
// So when the first surface is much higher than the car at that place, a second ray starts just above the car and finds the road it is on.
// AI cars take their ground from a table instead: while the track loads, before there are cars, the physics walks along the centre line and
// asks for 6 points across the road at every node. Those answers follow the height of the node before (Table): a sudden step up is a bridge.
// With cars on both levels at the same place the tire's own history decides: the physics keeps one
// number per tire (the "cookie"), hands it in with every question and stores the number from the answer; Heat 5 leaves it unused, here it
// holds the last ground height and place.
// Off at every track without the line.
using System;
using System.Reflection;
using HarmonyLib;
using NHostData;
using UnityEngine;

namespace H5TrackExtras
{
	public static class TwoLevels
	{
		public const float Step = 3f;            // a surface this much above the car is another level (a bridge needs more clearance)
		public const float Above = 2.5f;         // the second ray starts this much above the car (or the last ground)

		private static WeakReference s_for;      // the terrain provider (one per loaded track) s_on was read for
		private static bool s_on, s_failed, s_said;
		private static int s_mask;

		// where the cars are, read once per physics step
		private const float Reach = 8f;          // a question further than this from every car keeps the game's answer
		private static readonly Vector3[] s_cars = new Vector3[64];
		private static int s_carCount;
		private static float s_carTime = -1f;

		// the last node's 6 answers while the road table is filled (all within one physics step)
		private const int Row = 6;
		private const float RowReach = 30f;      // from any point of a node to any point of the next one
		private static readonly Vector3[] s_row = new Vector3[Row];
		private static readonly float[] s_rowTime = new float[Row];
		private static int s_rowNext, s_fixed;
		private static FieldInfo s_rco;

		public static void Install(Harmony h)
		{
			MethodInfo m = AccessTools.Method(typeof(MGITerrainProvider), "perform_query");
			if (m == null)
			{
				Entrypoint.Log("two levels: MGITerrainProvider.perform_query not found - not hooked");
				return;
			}
			s_rco = AccessTools.Field(typeof(MGIPhysXProvider), "m_rco");
			if (s_rco == null)
			{
				Entrypoint.Log("two levels: MGIPhysXProvider.m_rco not found - not hooked");
				return;
			}
			h.Patch(m, null, new HarmonyMethod(typeof(TwoLevels), "After"));
			Entrypoint.Log("two levels: hooked (slot.txt two_levels for a track that crosses over itself)");
		}

		private static void After(MGITerrainProvider __instance, ref TerrainHeightResult __0, TerrainHeightQuery __1, ref bool __result)
		{
			if (!__result || s_failed) return;
			try
			{
				if (s_for == null || !ReferenceEquals(s_for.Target, __instance)) { if (!Read(__instance)) return; }
				if (!s_on) return;
				ReadCars();
				float last;
				bool table = __1.cur_cookie == -1 && (__1.flags & 15) == 15;      // the table's questions (and a new tire's first one)
				bool follow = false, lower = false;
				last = 0f;
				if (table) follow = Follow(__0.height, __1.x, __1.z, out lower, out last);
				if (!follow) lower = Level(__0.height, __1, out last);
				if (!table && s_fixed > 0)
				{
					Entrypoint.Log("two levels: road table for AI cars: " + s_fixed + " points put on the lower level");
					s_fixed = 0;
				}
				if (lower)
				{
					RaycastHit hit;
					if (Physics.Raycast(new Ray(new Vector3(__1.x, last + Above, __1.z), Vector3.down), out hit, Above + 4f * Step, s_mask) && hit.normal.y > 0.1f)
					{
						if (!s_said) Entrypoint.Log("two levels: first use at " + (int)__1.x + ", " + (int)__1.z + ": ground " + hit.point.y.ToString("0.0") + " kept, surface above at " + __0.height.ToString("0.0"));
						s_said = true;
						if (follow) s_fixed++;
						lower = false;                                            // found
						__0.height = hit.point.y;
						__0.normal = new MGIGeom.Point3D(hit.normal);
						if ((__1.flags & 4) != 0)
						{
							__0.surface_type = 0;                                 // as the game does it: 0 when it is not a mesh
							MeshCollider mc = hit.collider as MeshCollider;
							if (mc != null) __0.surface_type = (int)__instance.GetSurfaceTypeForCollider(mc);
						}
					}
				}
				if (table && !lower) Remember(__1.x, __0.height, __1.z);
				__0.new_cookie = Encode(__1.x, __1.z, __0.height, s_carTime);
			}
			catch (Exception ex)
			{
				s_failed = true;
				Entrypoint.Log("two levels failed (off until the game restarts): " + ex);
			}
		}

		// false: the event is not known yet, ask again at the next question
		private static bool Read(MGITerrainProvider p)
		{
			MGIOptionsHub hub = MGIOptionsHub.GetGlobal();
			IEventInfo ev = hub == null ? null : hub.GetEventInfo();
			string cur = ev == null || ev.track == null ? null : ev.track.resourceId;
			if (string.IsNullOrEmpty(cur)) return false;
			s_on = false; s_said = false; s_carTime = -1f; s_carCount = 0; s_fixed = 0;
			for (int i = 0; i < Row; i++) s_rowTime[i] = -2f;
			foreach (Tracks.Slot slot in Tracks.Slots())
				if (slot.S("id") == cur) { s_on = (slot.S("two_levels") ?? "").Trim() == "1"; break; }
			s_mask = 1 << (LayerMask.NameToLayer("Terrain") & 31);
			s_for = new WeakReference(p);
			if (s_on) Entrypoint.Log("two levels: on for " + cur);
			return true;
		}

		// 31 bits, never negative (-1 and 0 = no number): height in 25 cm steps from -128 m (10 bits), place in 32 m cells that repeat every
		// 2 km (6 + 6 bits), time in 0.1 s that repeats every 51 s (9 bits)
		public static int Encode(float x, float z, float y, float time)
		{
			int h = (int)Math.Round((y + 128f) * 4f);
			if (h < 1 || h > 1023) return -1;
			return (h << 21) | ((Cell(x) & 63) << 15) | ((Cell(z) & 63) << 9) | (Tick(time) & 511);
		}

		// false: no number, older than half a second (the car may have been on the other level since), or from another place
		public static bool Decode(int cookie, float x, float z, float time, out float y)
		{
			y = (cookie >> 21) / 4f - 128f;
			return cookie > 0 && ((Tick(time) - cookie) & 511) <= 5 && Close(cookie >> 15, Cell(x)) && Close(cookie >> 9, Cell(z));
		}

		private static int Cell(float v) { return (int)Math.Floor(v / 32f); }

		private static int Tick(float t) { return (int)(t * 10f); }

		private static bool Close(int a, int cell)
		{
			int d = (a - cell) & 63;
			return d <= 1 || d == 63;
		}

		// true: there are answers from the node before; then lower = 'top' is a bridge over it. The highest of them counts: a banked road is
		// several metres higher at one edge than at the other.
		private static bool Follow(float top, float x, float z, out bool lower, out float last)
		{
			bool any = false;
			last = -1000f;
			for (int i = 0; i < Row; i++)
			{
				float dx = s_row[i].x - x, dz = s_row[i].z - z;
				if (s_rowTime[i] != s_carTime || dx * dx + dz * dz > RowReach * RowReach) continue;
				any = true;
				if (s_row[i].y > last) last = s_row[i].y;
			}
			lower = any && top > last + Step;
			return any;
		}

		private static void Remember(float x, float y, float z)
		{
			s_row[s_rowNext] = new Vector3(x, y, z);
			s_rowTime[s_rowNext] = s_carTime;
			s_rowNext = (s_rowNext + 1) % Row;
		}

		// true: the car this question is for is below the surface 'top'; last = the height to look down from (+ Above)
		private static bool Level(float top, TerrainHeightQuery q, out float last)
		{
			float below = Reach * Reach, on = Reach * Reach;      // squared distance of the nearest car below / on that surface
			last = 0f;
			for (int i = 0; i < s_carCount; i++)
			{
				float dx = s_cars[i].x - q.x, dz = s_cars[i].z - q.z, d = dx * dx + dz * dz;
				if (d >= Reach * Reach) continue;
				if (top > s_cars[i].y + Step) { if (d < below) { below = d; last = s_cars[i].y; } }
				else if (d < on) on = d;
			}
			if (below >= Reach * Reach) return false;
			if (on >= Reach * Reach) return true;
			float own;                                            // cars on both levels here
			if (Decode(q.cur_cookie, q.x, q.z, s_carTime, out own))
			{
				last = own;
				return top > own + Step;
			}
			return below < on;
		}

		private static void ReadCars()
		{
			float now = Time.time;                                // inside a physics step: that step's time
			if (now == s_carTime && s_carCount > 0) return;
			s_carTime = now;
			s_carCount = 0;
			MGIPhysXProvider px = MGIPhysXProvider.GetGlobal();
			System.Collections.IList list = px == null ? null : s_rco.GetValue(px) as System.Collections.IList;
			int n = list == null ? 0 : Math.Min(list.Count, s_cars.Length);
			for (int i = 0; i < n; i++)
			{
				if (list[i] == null) continue;
				Transform t = px.GetCarTransform(i);
				if (t != null) s_cars[s_carCount++] = t.position;
			}
		}
	}
}
