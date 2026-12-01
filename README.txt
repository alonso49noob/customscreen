Custom Loading Screens
Mod for Kerbal Space Program 1.12

Shows custom full-screen images while KSP loads a scene: Space Center,
VAB/SPH, Tracking Station and launching or switching to a vessel. It also
shows random, useless Kerbal tips (English and Spanish) and can play music
while loading.

Requirements
  Harmony (GameData/000_Harmony)

Install
  Unzip the release into your KSP folder. You should end up with
  GameData/CustomLoadingScreens.

Customize (everything is in GameData/CustomLoadingScreens/PluginData)
  Images    .png or .jpg in Screens. For per-scene images use the subfolders
            FLIGHT, EDITOR, TRACKSTATION or SPACECENTER.
  Music     .mp3 or .wav in Music (Windows only).
  Tips      tips.en.cfg and tips.es.cfg
  Settings  settings.cfg: scenes, scaling, timings, image rotation, volume
            and language.

Build
  Run build.ps1 (expects KSP in the default Steam folder).
  -Package creates the release zip in dist, -Install copies the mod into KSP.


Español
  Pantallas de carga personalizadas para KSP 1.12. Requiere Harmony.
  Descomprime el zip en la carpeta de KSP, pon tus imágenes en
  PluginData/Screens y tu música en PluginData/Music, y ajusta todo en
  PluginData/settings.cfg.
