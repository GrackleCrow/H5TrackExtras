// H5 Track Extras: features for add-on tracks as an H5 Core plugin, so track packages need no loader of their own:
//   - track ambience: <track>_ui\ambience.txt (crowd / pit road sounds, cone hit sounds) - TrackAmbience.cs
//   - career slot:    slot.txt career_replaces (an added track takes a stock track's race in the seasons / career) - CareerSwap.cs
//   - field cap:      slot.txt max_cars (a track with fewer pit stalls than 40) - FieldCap.cs
//   - AI settings:    slot.txt ai.<field> (where the AI drives on pit road, and more) - AiOverrides.cs
//   - two levels:     slot.txt two_levels (a track that crosses over itself on a bridge) - TwoLevels.cs
//   - top gear:       slot.txt top_gear (a longer top gear at a track with long straights) - TopGear.cs
// A loader that has a feature built in runs it itself and the plugin leaves that one off.
// Log: <game>\H5TrackLoader\track_extras.log (and loader.log).
using System;
using System.Reflection;
using System.Threading;
using HarmonyLib;

[assembly: AssemblyTitle("H5 Track Extras")]
[assembly: AssemblyProduct("H5 Track Extras")]
// H5 Core keeps the copy with the highest file version. Early builds inside track packages were numbered up to 1.2.1, so the file version
// goes on from there; the release number people see is AssemblyInformationalVersion / PluginInfo.Version.
[assembly: AssemblyVersion("1.7.1.0")]
[assembly: AssemblyFileVersion("1.7.1.0")]
[assembly: AssemblyInformationalVersion("1.1")]

namespace H5TrackExtras
{
	internal static class PluginInfo
	{
		public const string Version = "1.1";
		public const string LogName = "track_extras.log";
		public const string Short = "Track Extras plugin";
	}

	public static class Plugin
	{
		private static int s_started, s_hooked;
		private static bool s_amb, s_swap, s_ai;

		public static void Start()
		{
			if (Interlocked.Exchange(ref s_started, 1) == 1) return;
			try
			{
				try { System.IO.File.WriteAllText(Entrypoint.LogPath(), ""); } catch (Exception) { }   // a locked log must not stop the plugin
				Entrypoint.Log("H5 Track Extras " + PluginInfo.Version + " started; track loader " + (Loader.Asm == null ? "none found" : Loader.Asm.GetName().Name + " " + Loader.Version()));
				s_amb = Loader.T("H5TrackLoader.TrackAmbience") == null;
				s_swap = Loader.T("H5TrackLoader.CareerSwap") == null;
				Type tr = Loader.T("H5TrackLoader.Tracks");
				s_ai = tr == null || tr.GetMethod("AfterAdjustAI", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static) == null;
				if (!s_ai) Entrypoint.Log("ai settings: the running track loader has it built in - left to the loader");
				if (!s_amb) Entrypoint.Log("track ambience: the running track loader has it built in - left to the loader");
				if (!s_swap) Entrypoint.Log("career slot: the running track loader has it built in - left to the loader");
				AppDomain.CurrentDomain.AssemblyLoad += (s, e) => Check(e.LoadedAssembly);
				foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) Check(a);
			}
			catch (Exception ex)
			{
				Entrypoint.Log("start failed: " + ex);
			}
		}

		private static void Check(Assembly a)
		{
			if (a.GetName().Name != "Assembly-CSharp" || Interlocked.Exchange(ref s_hooked, 1) == 1) return;
			Harmony h = new Harmony("h5.trackextras");
			if (s_amb) try { TrackAmbience.Install(); } catch (Exception ex) { Entrypoint.Log("track ambience not hooked: " + ex); }
			if (s_swap) try { CareerSwap.Install(h); } catch (Exception ex) { Entrypoint.Log("career swap not hooked: " + ex); }
			if (s_ai) try { AiOverrides.Install(h); } catch (Exception ex) { Entrypoint.Log("ai settings not hooked: " + ex); }
			try { CarTrace.Install(); } catch (Exception ex) { Entrypoint.Log("car trace not started: " + ex.Message); }
			try { FieldCap.Install(h); } catch (Exception ex) { Entrypoint.Log("field cap not hooked: " + ex); }
			try { TopGear.Install(h); } catch (Exception ex) { Entrypoint.Log("top gear not hooked: " + ex); }
			try { TwoLevels.Install(h); } catch (Exception ex) { Entrypoint.Log("two levels not hooked: " + ex); }
		}
	}
}
