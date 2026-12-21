// Plugin start. A plugin must not load the game code (Assembly-CSharp) itself: H5 Core runs before Unity has registered its internal
// calls, and if the game code loads there, basic Unity calls stay broken and the game does not start. Two things would load it: H5 Core
// inspecting every class of the plugin (only when it finds no Doorstop.Entrypoint.Start), and entering Plugin.Start, whose class uses
// game types. So H5 Core finds this class, and Plugin.Start waits until Unity has loaded the game code.
// Keep this class free of game, Unity and Harmony types.
using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Doorstop
{
	public static class Entrypoint
	{
		private static int s_go;

		public static void Start()
		{
			AppDomain.CurrentDomain.AssemblyLoad += OnLoad;
			foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) Check(a);
		}

		private static void OnLoad(object sender, AssemblyLoadEventArgs e) { Check(e.LoadedAssembly); }

		private static void Check(Assembly a)
		{
			if (a.GetName().Name != "Assembly-CSharp" || Interlocked.Exchange(ref s_go, 1) == 1) return;
			AppDomain.CurrentDomain.AssemblyLoad -= OnLoad;
			// caught here, not in Go: a type that cannot load fails before Go's own code runs, and must not stop the game's load
			try { Go(); }
			catch (Exception ex)
			{
				try { File.AppendAllText(Path.Combine(Path.GetDirectoryName(typeof(Entrypoint).Assembly.Location), "../track_extras.log"), "start failed: " + ex + Environment.NewLine); } catch { }
			}
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		private static void Go() { H5TrackExtras.Plugin.Start(); }
	}
}
