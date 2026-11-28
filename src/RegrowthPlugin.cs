using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace ResourceRegrowth
{
	/*
		Server-side only: runs on a dedicated server, changes world objects directly, and needs
		nothing on clients. Depends on BepInEx and nothing else. Patches three game methods, each only
		with its part switched on: ZoneSystem.SpawnLocation with [Zones], to place a location of a zone
		generated again the way round it was (ZoneReset); WearNTear.Destroy with [LocationObjects], to
		tell a piece it put back that fell for lack of support (Regrowth.OnFell); ZoneSystem.SpawnZone with
		[CopperDeposits] or [SilverVeins] OverDeepestHole, to raise the copper deposits and silver veins of a zone as it is generated.
	*/
	[BepInPlugin(GUID, PluginName, PluginVersion)]
	public class RegrowthPlugin : BaseUnityPlugin
	{
		public const string GUID = "sarkasticeu.resource_regrowth";
		public const string PluginName = "Sarkastic.gg Resource Regrowth";
		public const string PluginVersion = "0.9.5";

		internal static ManualLogSource Log;
		// Whether ZoneSystem.SpawnLocation is patched for zone resets (only at startup, with Zones on), or failed to be.
		internal static bool SpawnLocationPatched, SpawnLocationPatchFailed;
		// Whether WearNTear.Destroy is patched to tell fallen pieces (only at startup, with LocationObjects on), or failed to be.
		internal static bool DestroyPatched, DestroyPatchFailed;
		// Whether ZoneSystem.SpawnZone is patched to raise the copper deposits and silver veins of a zone generated now (only at startup, with an OverDeepestHole on), or failed to be.
		internal static bool SpawnZonePatched, SpawnZonePatchFailed;

		private Settings settings;
		private Regrowth regrowth;
		// Start threw: not tried again until the server restarts.
		private bool startFailed;

		private void Awake()
		{
			Log = Logger;
			settings = new Settings(Config);
			if (settings.ZonesEnabled.Value)
			{
				SpawnLocationPatched = Patch(typeof(ZoneSystem_SpawnLocation_Patch), "ZoneSystem.SpawnLocation");
				SpawnLocationPatchFailed = !SpawnLocationPatched;
			}
			if (settings.LocationObjectsEnabled.Value)
			{
				DestroyPatched = Patch(typeof(WearNTear_Destroy_Patch), "WearNTear.Destroy");
				DestroyPatchFailed = !DestroyPatched;
			}
			if (settings.CopperOverDeepestHole.Value >= 0f || settings.SilverOverDeepestHole.Value >= 0f)
			{
				SpawnZonePatched = Patch(typeof(ZoneSystem_SpawnZone_Patch), "ZoneSystem.SpawnZone");
				SpawnZonePatchFailed = !SpawnZonePatched;
			}
		}

		// A game update that changes a patched method stops only the part that needs it (see Regrowth.Start).
		private static bool Patch(System.Type patch, string method)
		{
			try
			{
				new HarmonyLib.Harmony(GUID).CreateClassProcessor(patch).Patch();
				return true;
			}
			catch (System.Exception e)
			{
				Log.LogError($"Could not patch {method}: {e}");
				return false;
			}
		}

		private void Update()
		{
			bool ready = settings.Enabled.Value && WorldReady();
			if (regrowth == null && ready && !startFailed)
			{
				regrowth = new Regrowth(this, settings);
				try
				{
					regrowth.Start();
				}
				catch (System.Exception e)
				{
					// Most likely a game update changed something this version uses. Without this it would fail again every frame.
					startFailed = true;
					Log.LogError($"Could not start, so nothing regrows until the server is restarted (a game update may need a new version of this mod): {e}");
					regrowth.Stop();
					regrowth = null;
				}
			}
			else if (regrowth != null && !ready)
			{
				regrowth.Stop();
				regrowth = null;
			}
			regrowth?.Tick(Time.unscaledDeltaTime);
		}

		private void OnDestroy()
		{
			regrowth?.Stop();
		}

		private static bool WorldReady()
		{
			return ZNet.instance && ZNet.instance.enabled && ZNet.instance.IsDedicated() && ZNet.instance.IsServer() && ZNet.World != null
				&& ZDOMan.instance != null && ZNetScene.instance && ObjectDB.instance
				&& ZoneSystem.instance && ZoneSystem.instance.LocationsGenerated;
		}
	}
}
