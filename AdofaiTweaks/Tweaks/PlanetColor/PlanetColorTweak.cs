using System.Collections.Generic;
using System.Reflection;
using AdofaiTweaks.Core;
using AdofaiTweaks.Core.Attributes;
using AdofaiTweaks.Strings;
using AdofaiTweaks.Utils;
using HarmonyLib;
using JetBrains.Annotations;
using UnityEngine;

namespace AdofaiTweaks.Tweaks.PlanetColor;

/// <summary>
/// A tweak for changing the planet colors to a custom color.
/// </summary>
[UsedImplicitly]
[RegisterTweak(
    id: "planet_color",
    settingsType: typeof(PlanetColorSettings),
    patchesType: typeof(PlanetColorPatches))]
public class PlanetColorTweak : Tweak
{
    /// <inheritdoc/>
    public override string Name =>
        TweakStrings.Get(TranslationKeys.PlanetColor.NAME);

    /// <inheritdoc/>
    public override string Description =>
        TweakStrings.Get(TranslationKeys.PlanetColor.DESCRIPTION);

    [SyncTweakSettings]
    private static PlanetColorSettings Settings { get; set; }

    /// <inheritdoc/>
    public override void OnSettingsGUI() {
        foreach (var colorProfile in Settings.ColorProfiles) {
            colorProfile.ShowGUISettings(() => UpdatePlanetColors(true));
        }
    }

    /// <inheritdoc/>
    public override void OnPatch() {
        UpdatePlanetColors(true);
    }

    /// <inheritdoc/>
    public override void OnUnpatch() {
        UpdatePlanetColors();
    }

    /// <inheritdoc/>
    public override void OnEnable() {
        Settings.Migrate();
    }

    private static void LoadPlanetColorWithRenderer(scrPlanet planet, bool updateMultiplanets = false)
    {
        var system = planet.planetarySystem;
        system.LoadPlanetColors(0);

        if (updateMultiplanets) {
            ForceUpdateAllPlanetColors(system);
        }
    }

    private static readonly MethodInfo ScrPlanetLoadPlanetColorMethod =
        AccessTools.Method(typeof(scrPlanet), "LoadPlanetColor");

    private static void LoadPlanetColor(scrPlanet planet) {
        ScrPlanetLoadPlanetColorMethod.Invoke(planet, []);
    }

    private static readonly MethodInfo PlanetRendererSetRingColorMethod = AccessTools.Method(typeof(PlanetRenderer), "SetRingColor");
    private static readonly MethodInfo PlanetRendererSetFaceColorMethod = AccessTools.Method(typeof(PlanetRenderer), "SetFaceColor");

    public static void UpdatePlanetColors(bool updateMultiplanets = false)
    {
        var redPlanet = PlanetGetter.RedPlanet;
        var bluePlanet = PlanetGetter.BluePlanet;
        var greenPlanet = PlanetGetter.GreenPlanet;
        scrPlanet loadColorWorkingPlanet = null;

        if (redPlanet != null) {
            if (AdofaiTweaks.ReleaseNumber >= 128) {
                loadColorWorkingPlanet = redPlanet;
            } else {
                LoadPlanetColor(redPlanet);
            }
        }

        if (bluePlanet != null) {
            if (AdofaiTweaks.ReleaseNumber >= 128) {
                loadColorWorkingPlanet = bluePlanet;
            } else {
                LoadPlanetColor(bluePlanet);
            }
        }

        if (greenPlanet != null) {
            if (AdofaiTweaks.ReleaseNumber >= 128) {
                LoadPlanetColorWithRenderer(greenPlanet, updateMultiplanets);
                return;
            }

            LoadPlanetColor(greenPlanet);
        }

        if (loadColorWorkingPlanet != null) {
            LoadPlanetColorWithRenderer(loadColorWorkingPlanet);
        }
    }

    public static void ForceUpdateAllPlanetColors(PlanetarySystem planetarySystem) {
        // TODO avoid hardcoding it later
        var colorProfiles = Settings.ColorProfiles;
        if (!colorProfiles[2].Enabled) {
            return;
        }

        for (var i = 2; i < planetarySystem.maxPlanetColors && i < planetarySystem.allPlanets.Count; i++) {
            if (colorProfiles.TryGetElementAt(i, out var profile) && profile.Enabled) {
                RefreshPlanetRenderer(
                    planetarySystem.allPlanets[i].planetRenderer,
                    profile.Body.SolidColor,
                    profile.Tail.SolidColor);
            }
        }
    }

    private static void RefreshPlanetRenderer(PlanetRenderer renderer, Color bodyColor, Color tailColor)
    {
        renderer.SetPlanetColor(bodyColor);
        renderer.SetCoreColor(bodyColor);
        renderer.SetTailColor(tailColor);
        PlanetRendererSetRingColorMethod?.Invoke(renderer, [bodyColor]);
        PlanetRendererSetFaceColorMethod?.Invoke(renderer, [bodyColor]);
    }
}
