// CustomLoadingScreens - pantallas de carga personalizadas para cambios de escena en KSP 1.12
// Muestra una imagen a pantalla completa al cargar el VAB/SPH, Tracking Station, KSC y al lanzar naves.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace CustomLoadingScreens
{
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public class LoadingScreenController : MonoBehaviour
    {
        public static LoadingScreenController Instance;

        // --- configuración ---
        float fadeOutTime = 0.6f;
        float minDisplayTime = 1.0f;
        float flightExtraDelay = 1.5f;
        float safetyTimeout = 30f;
        bool cover = true;
        bool showText = true;
        bool showTips = true;
        string loadingText = "Cargando";
        HashSet<GameScenes> scenes = new HashSet<GameScenes> { GameScenes.SPACECENTER, GameScenes.EDITOR, GameScenes.FLIGHT, GameScenes.TRACKSTATION };

        bool playMusic = true;
        float musicVolume = 0.6f;

        float rotateInterval = 4f;   // segundos entre imágenes; 0 = no rotar
        float rotateFadeTime = 0.6f; // duración del fundido cruzado entre imágenes
        bool rotateTips = true;      // cambiar también el consejo al cambiar de imagen

        // Parallax: el fondo y la capa delantera (archivo _fg) se mueven a distinta amplitud
        bool parallax = true;
        float parallaxBgAmplitude = 12f; // px a 1080p
        float parallaxFgAmplitude = 36f; // px a 1080p
        float parallaxBgZoom = 3f;       // % de zoom extra en el punto máximo del vaivén
        float parallaxFgZoom = 6f;
        float parallaxPeriod = 16f;      // segundos que dura un vaivén completo
        float parallaxFgHeight = 88f;    // altura de la capa delantera, % de la pantalla
        bool parallaxFramed = false;     // fondo dentro de un cuadro, como en GTA V
        const string FgSuffix = "_fg";   // fondo.png + fondo_fg.png = una pantalla con dos capas

        string language = "auto";
        bool tipsLoaded;
        string tipHeader = "CONSEJO KERBAL";
        List<string> generalTips = new List<string>();
        Dictionary<GameScenes, List<string>> sceneTips = new Dictionary<GameScenes, List<string>>();
        string lastTip;

        // Respaldo por si falta tips.cfg
        static readonly string[] fallbackTips =
        {
            "Consejo: Antes de despegar, verifica que el motor esté encendido.",
            "Consejo: Para alcanzar órbita, evita que tu trayectoria atraviese Kerbin.",
            "Consejo: Si el periapsis está bajo cero, no estás en una órbita muy sana.",
            "Consejo: Para circularizar, acelera cerca del apoapsis que acabas de crear.",
            "Consejo: Si el apoapsis sigue subiendo, quizá ya puedes dejar de acelerar.",
            "Consejo: Un TWR menor que 1 indica que Kerbin está ganando la discusión.",
            "Consejo: El giro de gravedad funciona mejor después de despegar, no antes.",
            "Consejo: Para llegar a la Muna, apunta donde estará cuando llegues.",
            "Consejo: Antes de aterrizar en la Muna, reduce la velocidad vertical.",
            "Consejo: Un paracaídas necesita atmósfera y algo que aún no haya impactado.",
            "Consejo: Para reentrar, coloca el escudo térmico entre la cápsula y el plasma.",
            "Consejo: La punta del cohete debe mirar hacia donde quieres ir. Normalmente arriba.",
            "Consejo: Si el cohete gira, añade control hasta que gire de forma menos educativa.",
            "Consejo: En el staging, enciende el motor antes de soltar la etapa que lo sostiene.",
            "Consejo: Separa una etapa cuando se quede sin combustible, no cuando te dé pena.",
            "Consejo: Para acoplar dos naves, colócalas en el mismo sitio a la misma velocidad.",
            "Consejo: El RCS ayuda a acoplar si también recuerdas llevar monopropelente.",
            "Consejo: Para tener comunicaciones, intenta no esconder la antena dentro de un tanque.",
            "Consejo: Los paneles solares producen más energía fuera de la sombra.",
            "Consejo: Guarda la ciencia antes de enviar al científico a una EVA improvisada.",
            "Consejo: Para recuperar ciencia, trae de vuelta la nave que contiene la ciencia.",
            "Consejo: El nodo de maniobra no se ejecuta solo; todavía necesitas quemar el motor.",
            "Consejo: Una maniobra cuesta menos delta-v si no necesitas corregirla tres veces.",
            "Consejo: Para aerofrenar, visita un planeta que tenga atmósfera antes de frenar.",
            "Consejo: Si el mapa dice impacto, la trayectoria ha tomado una decisión por ti.",
            "Consejo: En Eve, lleva más delta-v del que crees; luego lleva aún más.",
            "Consejo: Antes de una transferencia interplanetaria, sal del planeta actual.",
            "Consejo: Para volver a Kerbin, apunta a Kerbin y no al espacio entre planetas.",
            "Consejo: Las alas funcionan mejor cuando no apuntan en direcciones creativas.",
            "Consejo: Pon ruedas bajo el avión si quieres que la pista participe en el despegue.",
            "Consejo: El tren de aterrizaje va abajo hasta que aterrices; después es negociable.",
            "Consejo: Si una cápsula vuelve sin escudo térmico, la próxima puede llevar uno.",
            "Consejo: Jeb sonríe porque no ha visto la lista de etapas.",
            "Consejo: Antes de EVA, confirma que el kerbal y la nave comparten una órbita.",
            "Consejo: Un aterrizaje propulsado mejora cuando el motor apunta al suelo.",
            "Consejo: Si necesitas frenar, no sigas acelerando en la misma dirección.",
            "Consejo: Las patas de aterrizaje funcionan mejor cuando se despliegan antes del suelo.",
            "Consejo: Una sonda sin batería sigue siendo una sonda, pero muy silenciosa.",
            "Consejo: El SAS puede orientar la nave; no puede negociar con la física.",
            "Consejo: Si el cohete se desarma al despegar, considera añadir menos cohete.",
            "Consejo: La estación espacial será más estable si todas sus piezas siguen unidas.",
            "Consejo: El botón de revertir vuelo es una herramienta de ingeniería iterativa."
        };

        string rootDir;
        string screensDir;
        System.Random rng = new System.Random();

        // --- estado ---
        enum State { Hidden, WaitingForScene, Holding, FadingOut }
        State state = State.Hidden;
        float alpha;

        // Una pantalla: el fondo y, si existe su archivo _fg, la capa delantera con transparencia
        class Slide
        {
            public Texture2D bg;
            public Texture2D fg;
            public void Release()
            {
                if (bg != null) UnityEngine.Object.Destroy(bg);
                if (fg != null) UnityEngine.Object.Destroy(fg);
                bg = null;
                fg = null;
            }
        }
        Slide current;
        Slide previous;               // pantalla saliente durante el fundido cruzado
        float parallaxTime;           // reloj del parallax: acumula dt limitado, no salta tras una carga
        List<string> imageFiles = new List<string>();
        string currentFile;
        float nextRotateTime;         // tiempo (real) del próximo cambio de imagen
        float crossfadeStart = -1f;   // < 0 = sin fundido cruzado en curso
        GameScenes targetScene;
        bool sceneReady;
        float readyTime;        // tiempo (real) en que la escena quedó lista
        float sceneLoadedTime;  // tiempo en que la escena terminó de cargar (GUIReady)
        string currentTip;
        GUIStyle textStyle, shadowStyle, tipStyle, tipShadowStyle, headerStyle;
        Texture2D black;

        void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            rootDir = Path.Combine(KSPUtil.ApplicationRootPath, "GameData/CustomLoadingScreens/PluginData");
            screensDir = Path.Combine(rootDir, "Screens");
            LoadSettings();
            // Los consejos se cargan en la primera pantalla (ver PickTip): al arrancar KSP
            // el Localizer todavía no sabe el idioma.

            black = new Texture2D(1, 1);
            black.SetPixel(0, 0, Color.black);
            black.Apply();

            GameEvents.onLevelWasLoadedGUIReady.Add(OnGUIReady);
            GameEvents.onFlightReady.Add(OnFlightReady);

            try
            {
                var harmony = new Harmony("customloadingscreens");
                harmony.Patch(AccessTools.Method(typeof(HighLogic), "LoadScene", new Type[] { typeof(GameScenes) }),
                    new HarmonyMethod(typeof(LoadingScreenController), "LoadScenePrefix"));
                Debug.Log("[CustomLoadingScreens] Listo. Imágenes en " + screensDir);
            }
            catch (Exception e)
            {
                Debug.LogError("[CustomLoadingScreens] No se pudo parchear HighLogic.LoadScene: " + e);
            }
        }

        void LoadSettings()
        {
            string path = Path.Combine(rootDir, "settings.cfg");
            if (!File.Exists(path)) return;
            ConfigNode root = ConfigNode.Load(path);
            if (root == null) return;
            ConfigNode n = root.GetNode("CUSTOM_LOADING_SCREENS") ?? root;
            n.TryGetValue("fadeOutTime", ref fadeOutTime);
            n.TryGetValue("minDisplayTime", ref minDisplayTime);
            n.TryGetValue("flightExtraDelay", ref flightExtraDelay);
            n.TryGetValue("safetyTimeout", ref safetyTimeout);
            n.TryGetValue("showText", ref showText);
            n.TryGetValue("showTips", ref showTips);
            n.TryGetValue("loadingText", ref loadingText);
            n.TryGetValue("tipHeader", ref tipHeader);
            n.TryGetValue("language", ref language);
            n.TryGetValue("playMusic", ref playMusic);
            n.TryGetValue("musicVolume", ref musicVolume);
            n.TryGetValue("rotateInterval", ref rotateInterval);
            n.TryGetValue("rotateFadeTime", ref rotateFadeTime);
            n.TryGetValue("rotateTips", ref rotateTips);
            n.TryGetValue("parallax", ref parallax);
            n.TryGetValue("parallaxBgAmplitude", ref parallaxBgAmplitude);
            n.TryGetValue("parallaxFgAmplitude", ref parallaxFgAmplitude);
            n.TryGetValue("parallaxBgZoom", ref parallaxBgZoom);
            n.TryGetValue("parallaxFgZoom", ref parallaxFgZoom);
            n.TryGetValue("parallaxPeriod", ref parallaxPeriod);
            n.TryGetValue("parallaxFgHeight", ref parallaxFgHeight);
            n.TryGetValue("parallaxFramed", ref parallaxFramed);
            string mode = n.GetValue("scaleMode");
            if (!string.IsNullOrEmpty(mode)) cover = !mode.Trim().Equals("fit", StringComparison.OrdinalIgnoreCase);
            string s = n.GetValue("scenes");
            if (!string.IsNullOrEmpty(s))
            {
                scenes.Clear();
                foreach (string part in s.Split(new char[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    try { scenes.Add((GameScenes)Enum.Parse(typeof(GameScenes), part.Trim(), true)); }
                    catch { Debug.LogWarning("[CustomLoadingScreens] Escena desconocida: " + part); }
                }
            }
        }

        string ResolveLanguage()
        {
            if (!string.IsNullOrEmpty(language) && !language.Equals("auto", StringComparison.OrdinalIgnoreCase))
                return language.Trim().ToLowerInvariant();
            try
            {
                string l = KSP.Localization.Localizer.CurrentLanguage;
                if (!string.IsNullOrEmpty(l)) return l.ToLowerInvariant();
            }
            catch (Exception) { }
            return "en-us";
        }

        // Devuelve, en orden de preferencia, los nombres de archivo de consejos a probar
        // para un idioma de KSP como "es-es", "es-mx" o "en-us". Se usa el primero que exista.
        List<string> TipFileCandidates(string lang)
        {
            List<string> names = new List<string>();
            string l = (lang ?? "").Trim().ToLowerInvariant().Replace('_', '-');
            // 1) variante exacta (tips.es-mx.cfg), 2) idioma base (tips.es.cfg), 3) inglés
            if (l.Length > 0) names.Add("tips." + l + ".cfg");
            int dash = l.IndexOf('-');
            if (dash > 0) names.Add("tips." + l.Substring(0, dash) + ".cfg");
            names.Add("tips.en.cfg");
            names.Add("tips.cfg"); // nombre antiguo de un solo idioma
            // Quitar duplicados conservando el orden (p. ej. lang = "en")
            List<string> unique = new List<string>();
            foreach (string n in names) if (!unique.Contains(n)) unique.Add(n);
            return unique;
        }

        void LoadTips()
        {
            string lang = ResolveLanguage();
            string path = null;
            foreach (string name in TipFileCandidates(lang))
            {
                string p = Path.Combine(rootDir, name);
                if (File.Exists(p)) { path = p; break; }
            }
            ConfigNode root = path != null ? ConfigNode.Load(path) : null;
            ConfigNode n = root == null ? null : (root.GetNode("KERBAL_TIPS") ?? root);
            Debug.Log("[CustomLoadingScreens] Idioma: " + lang + " -> " + (path == null ? "(sin archivo)" : Path.GetFileName(path)));
            if (n != null)
            {
                n.TryGetValue("header", ref tipHeader);
                n.TryGetValue("loading", ref loadingText);
                foreach (ConfigNode child in n.GetNodes())
                {
                    string[] tips = child.GetValues("tip");
                    if (child.name.Equals("ANY", StringComparison.OrdinalIgnoreCase))
                    {
                        generalTips.AddRange(tips);
                        continue;
                    }
                    try
                    {
                        GameScenes sc = (GameScenes)Enum.Parse(typeof(GameScenes), child.name, true);
                        if (!sceneTips.ContainsKey(sc)) sceneTips[sc] = new List<string>();
                        sceneTips[sc].AddRange(tips);
                    }
                    catch { Debug.LogWarning("[CustomLoadingScreens] Sección de tips desconocida: " + child.name); }
                }
            }
            if (generalTips.Count == 0 && sceneTips.Count == 0)
            {
                foreach (string t in fallbackTips) generalTips.Add(t.Replace("Consejo: ", ""));
            }
            int total = generalTips.Count;
            foreach (List<string> l in sceneTips.Values) total += l.Count;
            Debug.Log("[CustomLoadingScreens] " + total + " consejos cargados");
        }

        string PickTip(GameScenes scene)
        {
            List<string> pool = new List<string>(generalTips);
            List<string> extra;
            // Los tips de la escena salen el doble de seguido que los generales
            if (sceneTips.TryGetValue(scene, out extra)) { pool.AddRange(extra); pool.AddRange(extra); }
            if (pool.Count == 0) return null;
            string tip = pool[rng.Next(pool.Count)];
            for (int i = 0; i < 5 && tip == lastTip && pool.Count > 1; i++) tip = pool[rng.Next(pool.Count)];
            lastTip = tip;
            return tip;
        }

        // ---------------- Música (MCI de Windows) ----------------
        // Se usa winmm en vez del audio de Unity: sigue sonando aunque el hilo principal
        // esté bloqueado cargando la escena y no depende del AudioListener de la cámara.
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        static extern int mciSendString(string command, StringBuilder ret, int retLen, IntPtr callback);

        const string Alias = "clsmusic";
        bool musicOpen;
        bool musicPlaying;
        int musicLengthMs;
        int lastPositionMs;
        int lastVolume = -1;

        static int Mci(string cmd, StringBuilder ret)
        {
            return mciSendString(cmd, ret, ret == null ? 0 : ret.Capacity, IntPtr.Zero);
        }

        static int MciInt(string cmd)
        {
            StringBuilder sb = new StringBuilder(64);
            if (Mci(cmd, sb) != 0) return 0;
            int v;
            return int.TryParse(sb.ToString(), out v) ? v : 0;
        }

        bool OpenMusic()
        {
            if (musicOpen) return true;
            if (Application.platform != RuntimePlatform.WindowsPlayer) return false;
            string dir = Path.Combine(rootDir, "Music");
            if (!Directory.Exists(dir)) return false;
            List<string> files = new List<string>();
            foreach (string f in Directory.GetFiles(dir))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".mp3" || ext == ".wav") files.Add(f);
            }
            if (files.Count == 0) return false;

            string file = files[rng.Next(files.Count)].Replace('/', '\\');
            int err = Mci("open \"" + file + "\" type mpegvideo alias " + Alias, null);
            if (err != 0)
            {
                Debug.LogWarning("[CustomLoadingScreens] No se pudo abrir la música (MCI " + err + "): " + file);
                return false;
            }
            Mci("set " + Alias + " time format milliseconds", null);
            musicLengthMs = MciInt("status " + Alias + " length");
            musicOpen = true;
            Debug.Log("[CustomLoadingScreens] Música: " + Path.GetFileName(file) + " (" + (musicLengthMs / 1000) + " s)");
            return true;
        }

        void StartMusic()
        {
            if (!playMusic || musicPlaying || !OpenMusic()) return;
            int from = Mathf.Clamp(StartPositionMs(musicLengthMs, lastPositionMs), 0, Mathf.Max(0, musicLengthMs - 1000));
            lastVolume = -1;
            SetMusicVolume(1f);
            Mci("play " + Alias + " from " + from + " repeat", null);
            musicPlaying = true;
        }

        void StopMusic()
        {
            if (!musicPlaying) return;
            lastPositionMs = MciInt("status " + Alias + " position");
            Mci("pause " + Alias, null);
            musicPlaying = false;
        }

        void SetMusicVolume(float fade)
        {
            // MCI usa 0..1000. Respeta también el volumen general de KSP.
            int vol = Mathf.RoundToInt(1000f * Mathf.Clamp01(musicVolume * GameSettings.MASTER_VOLUME * fade));
            if (vol == lastVolume) return;
            lastVolume = vol;
            Mci("setaudio " + Alias + " volume to " + vol, null);
        }

        // Decide en qué milisegundo empieza la canción cada vez que aparece la pantalla de carga.
        // lengthMs: duración total de la canción. lastPositionMs: dónde se quedó la vez anterior (0 la primera vez).
        int StartPositionMs(int lengthMs, int lastPositionMs)
        {
            // Siempre desde el inicio: la intro es la parte más reconocible.
            return 0;
        }

        void OnApplicationQuit()
        {
            if (musicOpen) Mci("close " + Alias, null);
            musicOpen = false;
        }

        // ---------------- Harmony ----------------
        // Nunca cancela ni retrasa la carga: solo enciende la pantalla y deja que el
        // LoadScene original siga en la misma llamada. Retrasarlo unos frames dejaba vivos
        // los singletons de la escena anterior (StageManager, VesselLabels...) y KSP
        // destruía los nuevos: sin etapas al lanzar desde el VAB y sin Esc al revertir.
        public static bool LoadScenePrefix(object[] __args)
        {
            LoadingScreenController c = Instance;
            if (c == null) return true;
            try
            {
                GameScenes scene = (GameScenes)__args[0];
                if (c.state == State.WaitingForScene)
                {
                    c.targetScene = scene; // segunda llamada durante la misma carga
                }
                else if (c.ShouldShow(scene))
                {
                    c.Show(scene);
                }
            }
            catch (Exception e)
            {
                // Un error aquí no debe impedir el cambio de escena
                Debug.LogError("[CustomLoadingScreens] Error al mostrar la pantalla: " + e);
            }
            return true;
        }

        bool ShouldShow(GameScenes scene)
        {
            GameScenes from = HighLogic.LoadedScene;
            if (from == GameScenes.LOADING || from == GameScenes.LOADINGBUFFER) return false;
            if (!scenes.Contains(scene)) return false;
            return PickImage(scene);
        }

        bool PickImage(GameScenes scene)
        {
            List<string> files = new List<string>();
            // Carpeta específica por escena (Screens/FLIGHT, Screens/EDITOR...) tiene prioridad
            AddImages(Path.Combine(screensDir, scene.ToString()), files);
            if (files.Count == 0) AddImages(screensDir, files);
            if (files.Count == 0) return false;

            string file = files[rng.Next(files.Count)];
            Slide slide = LoadSlide(file);
            if (slide == null) return false;
            ClearPrevious();
            if (current != null) current.Release();
            current = slide;
            currentFile = file;
            imageFiles = files;
            nextRotateTime = Time.realtimeSinceStartup + rotateInterval;
            return true;
        }

        static Slide LoadSlide(string file)
        {
            Texture2D bg = LoadTexture(file);
            if (bg == null) return null;
            Slide s = new Slide { bg = bg };
            string fgFile = FindForeground(file);
            if (fgFile != null) s.fg = LoadTexture(fgFile);
            return s;
        }

        // Busca "nombre_fg.*" junto a "nombre.*" sin distinguir mayúsculas (Linux/macOS sí las distinguen)
        static string FindForeground(string file)
        {
            string want = Path.GetFileNameWithoutExtension(file) + FgSuffix;
            foreach (string f in Directory.GetFiles(Path.GetDirectoryName(file)))
            {
                if (IsImage(f) && Path.GetFileNameWithoutExtension(f).Equals(want, StringComparison.OrdinalIgnoreCase))
                    return f;
            }
            return null;
        }

        static bool IsImage(string f)
        {
            string ext = Path.GetExtension(f).ToLowerInvariant();
            return ext == ".png" || ext == ".jpg" || ext == ".jpeg";
        }

        static bool IsForeground(string f)
        {
            return Path.GetFileNameWithoutExtension(f).EndsWith(FgSuffix, StringComparison.OrdinalIgnoreCase);
        }

        static Texture2D LoadTexture(string file)
        {
            try
            {
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(File.ReadAllBytes(file)))
                {
                    Destroy(tex);
                    return null;
                }
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                return tex;
            }
            catch (Exception e)
            {
                Debug.LogError("[CustomLoadingScreens] Error cargando " + file + ": " + e.Message);
                return null;
            }
        }

        // Cambia a otra imagen de la misma lista con fundido cruzado
        void RotateImage()
        {
            nextRotateTime = Time.realtimeSinceStartup + rotateInterval;
            if (imageFiles.Count < 2) return;
            string file = currentFile;
            while (file == currentFile) file = imageFiles[rng.Next(imageFiles.Count)];
            Slide slide = LoadSlide(file);
            if (slide == null) return;
            ClearPrevious();
            previous = current;
            current = slide;
            currentFile = file;
            crossfadeStart = Time.realtimeSinceStartup;
            if (showTips && rotateTips) currentTip = PickTip(targetScene);
        }

        void ClearPrevious()
        {
            if (previous != null) previous.Release();
            previous = null;
            crossfadeStart = -1f;
        }

        // Las capas _fg no son pantallas por sí solas: se cargan junto a su fondo
        static void AddImages(string dir, List<string> files)
        {
            if (!Directory.Exists(dir)) return;
            foreach (string f in Directory.GetFiles(dir))
            {
                if (IsImage(f) && !IsForeground(f)) files.Add(f);
            }
        }

        // ---------------- Lógica ----------------
        void Show(GameScenes scene)
        {
            targetScene = scene;
            sceneReady = false;
            sceneLoadedTime = -1f;
            if (!tipsLoaded) { tipsLoaded = true; LoadTips(); } // también trae "Cargando"/"Loading"
            currentTip = showTips ? PickTip(scene) : null;
            Debug.Log("[CustomLoadingScreens] Mostrando pantalla: " + HighLogic.LoadedScene + " -> " + scene);
            StartMusic();
            parallaxTime = 0f;
            // Opaca desde ya: no hay tiempo para un fundido de entrada, la escena empieza a
            // cargarse en este mismo frame y el OnGUI de este frame ya la dibuja.
            alpha = 1f;
            state = State.WaitingForScene;
        }

        void OnGUIReady(GameScenes scene)
        {
            if (state != State.WaitingForScene) return;
            sceneLoadedTime = Time.realtimeSinceStartup;
            if (scene != GameScenes.FLIGHT) MarkReady(0f);
        }

        void OnFlightReady()
        {
            if (state != State.WaitingForScene) return;
            MarkReady(flightExtraDelay);
        }

        void MarkReady(float extra)
        {
            sceneReady = true;
            readyTime = Time.realtimeSinceStartup + Mathf.Max(extra, minDisplayTime);
            state = State.Holding;
        }

        void Update()
        {
            // Limitar dt: tras una carga síncrona el primer frame trae un delta enorme
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float now = Time.realtimeSinceStartup;
            // Con el dt limitado, tras el congelamiento de la carga el movimiento sigue donde se quedó
            if (state != State.Hidden) parallaxTime += dt;
            if (crossfadeStart >= 0f && now - crossfadeStart >= rotateFadeTime) ClearPrevious();
            if (rotateInterval > 0f && (state == State.WaitingForScene || state == State.Holding) && now >= nextRotateTime)
                RotateImage();
            switch (state)
            {
                case State.WaitingForScene:
                    alpha = 1f;
                    if (sceneLoadedTime > 0f && Time.realtimeSinceStartup - sceneLoadedTime > safetyTimeout)
                        MarkReady(0f); // por si onFlightReady nunca llega
                    break;
                case State.Holding:
                    alpha = 1f;
                    if (sceneReady && Time.realtimeSinceStartup >= readyTime) state = State.FadingOut;
                    break;
                case State.FadingOut:
                    alpha = fadeOutTime <= 0f ? 0f : alpha - dt / fadeOutTime;
                    if (musicPlaying) SetMusicVolume(Mathf.Max(alpha, 0f));
                    if (alpha <= 0f)
                    {
                        alpha = 0f;
                        state = State.Hidden;
                        StopMusic();
                        ClearPrevious();
                        if (current != null) { current.Release(); current = null; }
                    }
                    break;
            }
        }

        // ---------------- Parallax ----------------
        // Movimiento común a las dos capas en el instante t (segundos del reloj acumulado).
        // x, y: dirección del desplazamiento, de -1 a 1; cada capa la multiplica por su amplitud.
        // zoom: de 0 a 1; cada capa lo multiplica por su % de zoom.
        // parallaxPeriod: segundos que dura un vaivén completo.
        void ParallaxMotion(float t, out float x, out float y, out float zoom)
        {
            // TODO(human): decide la curva del movimiento. Con estos ceros no se mueve nada.
            x = 0f;
            y = 0f;
            zoom = 0f;
        }

        // Dibuja una pantalla (fondo + capa delantera) con opacidad a.
        // mx, my y mz vienen de ParallaxMotion: el fondo los usa con poca amplitud y la capa
        // delantera con mucha; esa diferencia es lo que da la profundidad.
        void DrawSlide(Slide s, float a, float mx, float my, float mz)
        {
            float k = Screen.height / 1080f; // las amplitudes se configuran a 1080p
            GUI.color = new Color(1f, 1f, 1f, a);

            // Fondo: a pantalla completa o dentro de un cuadro con negro alrededor
            Rect area = parallaxFramed
                ? new Rect(Screen.width * 0.12f, Screen.height * 0.15f, Screen.width * 0.76f, Screen.height * 0.62f)
                : new Rect(0, 0, Screen.width, Screen.height);
            float amp = parallax ? parallaxBgAmplitude * k : 0f;
            float grow = parallax ? 1f + parallaxBgZoom / 100f * mz : 1f;
            // Se agranda lo justo para que el desplazamiento nunca deje ver los bordes
            float w = (area.width + 2f * amp) * grow, h = (area.height + 2f * amp) * grow;
            Rect bgRect = new Rect((area.width - w) / 2f + mx * amp, (area.height - h) / 2f + my * amp, w, h);
            GUI.BeginGroup(area); // recorta el fondo al área (en modo cuadro no se sale)
            GUI.DrawTexture(bgRect, s.bg, cover ? ScaleMode.ScaleAndCrop : ScaleMode.ScaleToFit, true);
            GUI.EndGroup();

            if (s.fg == null) return;
            // Capa delantera: centrada y anclada abajo, así el zoom la hace crecer hacia arriba
            // en vez de levantarle los pies. Se sale un 4 % por abajo, como el personaje de GTA V.
            float fAmp = parallax ? parallaxFgAmplitude * k : 0f;
            float fh = Screen.height * parallaxFgHeight / 100f * (parallax ? 1f + parallaxFgZoom / 100f * mz : 1f);
            float fw = fh * s.fg.width / s.fg.height;
            Rect fgRect = new Rect((Screen.width - fw) / 2f + mx * fAmp, Screen.height * 1.04f - fh + my * fAmp, fw, fh);
            GUI.DrawTexture(fgRect, s.fg, ScaleMode.StretchToFill, true);
        }

        void OnGUI()
        {
            if (state == State.Hidden || current == null) return;
            if (Event.current.type != EventType.Repaint) return;

            GUI.depth = -10000;
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            Rect full = new Rect(0, 0, Screen.width, Screen.height);
            GUI.DrawTexture(full, black);
            float mx = 0f, my = 0f, mz = 0f;
            if (parallax) ParallaxMotion(parallaxTime, out mx, out my, out mz);
            float blend = 1f;
            if (previous != null && crossfadeStart >= 0f)
            {
                blend = rotateFadeTime <= 0f ? 1f : Mathf.Clamp01((Time.realtimeSinceStartup - crossfadeStart) / rotateFadeTime);
                // En modo fit la imagen saliente se apaga para que no asome por las barras
                DrawSlide(previous, alpha * (cover ? 1f : 1f - blend), mx, my, mz);
            }
            DrawSlide(current, alpha * blend, mx, my, mz);
            GUI.color = new Color(1f, 1f, 1f, alpha);

            if (showText || showTips)
            {
                if (textStyle == null)
                {
                    textStyle = new GUIStyle(GUI.skin.label);
                    textStyle.fontSize = Mathf.Max(18, Screen.height / 30);
                    textStyle.fontStyle = FontStyle.Bold;
                    textStyle.alignment = TextAnchor.LowerRight;
                    textStyle.normal.textColor = Color.white;
                    shadowStyle = new GUIStyle(textStyle);
                    shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);

                    tipStyle = new GUIStyle(textStyle);
                    tipStyle.fontSize = Mathf.Max(14, Screen.height / 45);
                    tipStyle.alignment = TextAnchor.LowerLeft;
                    tipStyle.wordWrap = true;
                    tipShadowStyle = new GUIStyle(tipStyle);
                    tipShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
                    tipStyle.fontStyle = FontStyle.Normal;
                    tipShadowStyle.fontStyle = FontStyle.Normal;

                    headerStyle = new GUIStyle(tipStyle);
                    headerStyle.fontSize = Mathf.Max(12, Screen.height / 60);
                    headerStyle.fontStyle = FontStyle.Bold;
                    headerStyle.wordWrap = false;
                    headerStyle.normal.textColor = new Color(1f, 0.78f, 0.2f);
                }
                float m = Screen.height / 25f;
                bool drawTip = showTips && !string.IsNullOrEmpty(currentTip);
                if (drawTip)
                {
                    // Franja oscura inferior para que el texto se lea sobre cualquier imagen
                    float tipW = Screen.width * 0.62f;
                    float tipH = tipStyle.CalcHeight(new GUIContent(currentTip), tipW);
                    float headH = headerStyle.CalcHeight(new GUIContent(tipHeader), tipW);
                    float bandH = tipH + headH + m * 1.6f;
                    GUI.color = new Color(1f, 1f, 1f, alpha * 0.6f);
                    GUI.DrawTexture(new Rect(0, Screen.height - bandH, Screen.width, bandH), black);
                    GUI.color = new Color(1f, 1f, 1f, alpha);

                    float y = Screen.height - m - tipH;
                    GUI.Label(new Rect(m, y - headH - 4, tipW, headH), tipHeader, headerStyle);
                    Rect tipRect = new Rect(m, y, tipW, tipH);
                    GUI.Label(new Rect(tipRect.x + 2, tipRect.y + 2, tipW, tipH), currentTip, tipShadowStyle);
                    GUI.Label(tipRect, currentTip, tipStyle);
                }
                if (showText)
                {
                    int dots = (int)(Time.realtimeSinceStartup * 2f) % 4;
                    string txt = loadingText + new string('.', dots).PadRight(3);
                    Rect r = new Rect(0, 0, Screen.width - m, Screen.height - m);
                    GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), txt, shadowStyle);
                    GUI.Label(r, txt, textStyle);
                }
            }
            GUI.color = old;
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            GameEvents.onLevelWasLoadedGUIReady.Remove(OnGUIReady);
            GameEvents.onFlightReady.Remove(OnFlightReady);
        }
    }
}
