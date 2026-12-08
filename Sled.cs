// Slitta di Luca - a standing sled with a lantern-fuel Stirling engine.
// The sled is a real object in the world: point at it and hold to ride / dismount / pour fuel.
// Riding follows the travois: the sled has its own heading, turns towards where you look, never moves sideways.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppTLD.IntBackedUnit;
using Il2CppTLD.Interactions;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;

namespace SlittaDiLuca
{
    public static class Sled
    {
        // tunables (changeable live through POST /sled)
        public static float FullThrottle = 1.8f;       // extra speed while the sprint key is held
        public static float RunOverSpeed = 3.5f;       // metres per second above which the sled runs animals over
        public static float SpeedMultiplier = 4f;      // forward speed while riding, relative to walking
        public static float TankLiters = 5f;
        public static float LitersPerGameHourMoving = 1f;
        public static float LitersPerGameHourIdle = 0.2f;
        public static float WarmupSeconds = 20f;       // a Stirling needs its hot end hot
        public static float YOffset = 0f;              // height of the sled under the rider
        public static float TurnSpeed = 80f;           // degrees per second, like a heavy thing on snow
        const float RealSecondsPerGameHour = 300f;     // default day length: 2 real hours = 24 game hours
        static float RiderZ = 0.7f;                     // the footboard is 0.7 m behind the sled's centre

        public static bool Riding;
        public static bool Lit;            // the burner is alight (lit with a match, put out by hand)
        public static float Fuel;          // liters in the tank
        public static float Warm;          // 0..1
        static bool _exists;               // the sled has been placed somewhere
        static string _scene = "";
        static Vector3 _pos;
        static float _yaw;

        static float _heading;             // where the sled points while riding
        static Vector3 _lastPos;
        static bool _hasLast, _moving;
        static CharacterController _cc;
        static int _lastWholeLiter = -1;
        static MelonLogger.Instance _log;
        static Vector4 _savedBob;
        static bool _bobSaved;

        static GameObject _root, _fx, _smoke;
        static Transform _flywheel, _wheel, _flame, _needle, _rod;
        static float _crank, _wheelDrop;
        static bool _kit;                  // the sled is built from the parts composed in Blender (UserData/SlittaDiLuca/slitta.bin)
        static string _kitInfo = "";
        static readonly List<Transform> _kitWheels = new List<Transform>();
        static readonly List<float> _kitWheelY = new List<float>();
        static readonly List<Transform> _kitFly = new List<Transform>();
        static readonly List<Transform> _kitRods = new List<Transform>();
        static readonly List<Vector3> _kitRodBase = new List<Vector3>();
        static readonly List<int> _kitRodKind = new List<int>();
        static readonly List<Transform> _kitFlags = new List<Transform>();   // ribbons that flutter
        static readonly List<Vector3> _kitPlates = new List<Vector3>();      // the top of every cooking plate
        static readonly List<Material> _kitBelts = new List<Material>();
        static Transform _kitMarker;       // the level mark on the oil gauge
        static Vector3 _gaugeCenter;
        static float _beltOffset;
        // the oil gauge is tilted 35 degrees back towards the rider: its own "up" and the direction its face looks at
        static readonly Vector3 GaugeUp = new Vector3(0f, 0.819f, 0.574f), GaugeFace = new Vector3(0f, 0.574f, -0.819f);
        static Light _light, _lamp;
        static readonly List<TimedHoldInteraction> _rideZones = new List<TimedHoldInteraction>();
        static TimedHoldInteraction _fuelZone, _engineZone;
        static readonly Dictionary<IntPtr, float> _prog = new Dictionary<IntPtr, float>();
        static readonly Dictionary<IntPtr, bool> _was = new Dictionary<IntPtr, bool>();
        static float _lastAction;
        static bool _slideLoop, _engineLoop;
        static uint _slideId;
        static float _lastMoveTime = -10f, _fatigueHold = -1f;
        public static string EngineEvents = "Play_SndInvWhaleOilHeater_On_Start,Play_Bonfire,Play_SteamTrain_Boiler,Play_SteamTrain";
        static readonly List<uint> _engineIds = new List<uint>();
        static Material _dial;
        static string _layerInfo = "", _shaderInfo = "", _fxInfo = "", _sndInfo = "";

        static string StatePath => Slot.File("slitta");
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // ------------------------------------------------------------ state (one for every save: see Slot)
        public static void Init(MelonLogger.Instance log) { _log = log; }

        /// <summary>A save was loaded: forget the sled of the previous one and read this one's.</summary>
        public static void Reload()
        {
            if (_root != null) { try { PutOut(null); UnityEngine.Object.Destroy(_root); } catch { } _root = null; }
            Riding = false; Lit = false; Warm = 0f; Fuel = 0f; _exists = false; _scene = ""; _pos = Vector3.zero; _yaw = 0f;
            try
            {
                var path = StatePath;
                if (path == null || !File.Exists(path)) return;
                foreach (var line in File.ReadAllLines(path))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i), v = line.Substring(i + 1);
                    switch (k)
                    {
                        case "fuel": Fuel = float.Parse(v, Inv); break;
                        case "exists": _exists = v == "1"; break;
                        case "scene": _scene = v; break;
                        case "x": _pos.x = float.Parse(v, Inv); break;
                        case "y": _pos.y = float.Parse(v, Inv); break;
                        case "z": _pos.z = float.Parse(v, Inv); break;
                        case "yaw": _yaw = float.Parse(v, Inv); break;
                    }
                }
                Fuel = Mathf.Clamp(Fuel, 0f, TankLiters);
            }
            catch { }
        }

        static void Save()
        {
            try
            {
                var path = StatePath;
                if (path == null) return;
                File.WriteAllLines(path, new[]
                {
                    "fuel=" + Fuel.ToString("0.###", Inv), "exists=" + (_exists ? "1" : "0"), "scene=" + _scene,
                    "x=" + _pos.x.ToString("0.###", Inv), "y=" + _pos.y.ToString("0.###", Inv), "z=" + _pos.z.ToString("0.###", Inv),
                    "yaw=" + _yaw.ToString("0.#", Inv),
                });
            }
            catch { }
        }

        static void Say(string msg)
        {
            try { HUDMessage.AddMessage(msg, false, false); } catch { }
            _log?.Msg(msg);
        }

        // the game's .NET runtime only knows the invariant culture: write the decimal comma by hand
        static string L(float liters) => Lang.N(liters) + " L";

        public static Dictionary<string, object> Status()
        {
            var d = new Dictionary<string, object>
            {
                ["riding"] = Riding, ["lit"] = Lit, ["fuel"] = Math.Round(Fuel, 3), ["tank"] = TankLiters, ["warm"] = Math.Round(Warm, 2),
                ["speed"] = SpeedMultiplier, ["per_hour_moving"] = LitersPerGameHourMoving, ["per_hour_idle"] = LitersPerGameHourIdle,
                ["warmup_seconds"] = WarmupSeconds, ["y_offset"] = YOffset, ["turn_speed"] = TurnSpeed, ["exists"] = _exists,
                ["scene"] = _scene, ["travel"] = _travel, ["built"] = _root != null, ["layer"] = _layerInfo, ["shader"] = _shaderInfo,
                ["flame"] = _fxInfo, ["material"] = _gameMatInfo, ["kit"] = _kitInfo, ["sound"] = _sndInfo, ["galley"] = Galley.Status(),
            };
            try
            {
                if (_root != null)
                {
                    var p = _root.transform.position;
                    d["sled_pos"] = new float[] { p.x, p.y, p.z };
                }
                var cam = GameManager.GetMainCamera();
                var pt = GameManager.GetPlayerTransform();
                if (cam != null && pt != null) d["eye_height"] = Math.Round(cam.transform.position.y - pt.position.y, 2);
            }
            catch { }
            return d;
        }

        // ------------------------------------------------------------ sound (the game's own events)
        // The sound follows the sled (position tracking); if the game refuses, it is played on the player instead.
        public static uint Snd(string ev)
        {
            uint id = 0;
            try
            {
                var player = GameManager.GetPlayerObject();
                var go = _root != null ? _root : player;
                try { id = GameAudioManager.PlaySoundWithPositionTracking(ev, go, null, default); } catch { }
                string how = "sulla slitta";
                if (id == 0 && player != null) { id = GameAudioManager.PlaySound(ev, player); how = "sul giocatore"; }
                _sndInfo = ev + (id != 0 ? " ok (" + how + ")" : " (non parte)");
            }
            catch (Exception e) { _sndInfo = ev + ": " + e.Message; }
            _log?.Msg("suono " + _sndInfo);
            return id;
        }

        /// <summary>Sound test: play an event in a chosen way ("sled" tracked on the sled, "3d" on the sled, "player", "player3d"), or stop everything.</summary>
        public static string SndTest(string ev, string how)
        {
            var player = GameManager.GetPlayerObject();
            try
            {
                if (how == "stop")
                {
                    if (_root != null) GameAudioManager.StopAllSoundsFromGameObject(_root);
                    if (player != null) GameAudioManager.StopAllSoundsFromGameObject(player);
                    return "fermato";
                }
                uint id;
                if (how == "player") id = GameAudioManager.PlaySound(ev, player);
                else if (how == "player3d") id = GameAudioManager.Play3DSound(ev, player);
                else if (how == "3d") id = GameAudioManager.Play3DSound(ev, _root != null ? _root : player);
                else if (how == "plain") id = GameAudioManager.PlaySound(ev, _root != null ? _root : player);
                else id = GameAudioManager.PlaySoundWithPositionTracking(ev, _root != null ? _root : player, null, default);
                return ev + " " + how + " id " + id;
            }
            catch (Exception e) { return ev + " " + how + " errore: " + e.Message; }
        }

        static readonly HashSet<string> _banks = new HashSet<string>();

        /// <summary>Load one of the game's sound banks (the train and the oil heater are only loaded where the game needs them).</summary>
        public static string LoadBank(string name)
        {
            if (_banks.Contains(name)) return name + " già caricato";
            try { AkBankManager.LoadBank(name, false, false); _banks.Add(name); _log?.Msg("banco di suoni " + name + " caricato"); return name + " caricato"; }
            catch (Exception e) { _log?.Warning("banco di suoni " + name + ": " + e.Message); return name + " errore: " + e.Message; }
        }

        static float _lastHit = -10f;

        /// <summary>The sled is heavy iron: at speed it runs over the animals in its way. Wolves, deer and rabbits die, the big ones are only hurt.</summary>
        static void RunOver(Vector3 riderPos, Vector3 dir, float speed)
        {
            if (speed < RunOverSpeed) return;
            try
            {
                // the sled reaches from the rider to the tip of the spear, 2.7 m ahead; it is narrower at the spear
                var list = BaseAiManager.m_BaseAis;
                if (list == null) return;
                for (int i = 0; i < list.Count; i++)
                {
                    var ai = list[i];
                    if (ai == null || ai.GetAiMode() == AiMode.Dead) continue;
                    var p = ai.transform.position;
                    if (Mathf.Abs(p.y - riderPos.y) > 1.5f) continue;
                    var sub = ai.m_AiSubType;
                    bool big = sub == AiSubType.Bear || sub == AiSubType.Moose;      // only bigger to hit: they die like the others
                    float dx = p.x - riderPos.x, dz = p.z - riderPos.z;
                    float along = dx * dir.x + dz * dir.z, side = Mathf.Abs(dx * dir.z - dz * dir.x);
                    float body = big ? 1.0f : 0.5f;         // how wide the animal itself is
                    if (along < 0.4f || along > 2.7f + body || side > (along > 1.9f ? 0.25f : 0.6f) + body) continue;
                    {
                        _lastHit = Time.time;
                        Dog.Kill(ai, riderPos);
                        Say(Lang.T("Hai investito ", "You ran over ") + (sub == AiSubType.Bear ? Lang.T("un orso.", "a bear.") : sub == AiSubType.Moose ? Lang.T("un alce.", "a moose.") : sub == AiSubType.Wolf ? Lang.T("un lupo.", "a wolf.") : sub == AiSubType.Stag ? Lang.T("un cervo.", "a deer.") : sub == AiSubType.Rabbit ? Lang.T("un coniglio.", "a rabbit.") : Lang.T("un animale.", "an animal.")));
                    }
                    Snd("Play_SteamTrain_Obstacle_Impact");
                }
            }
            catch (Exception e) { _log?.Warning("investimento: " + e.Message); }
        }

        static void StopId(ref uint id)
        {
            if (id == 0) return;
            try { GameAudioManager.StopPlayingID(ref id, 400); } catch { }
            id = 0;
        }

        /// <summary>Set one of the game's sound parameters (by its name in AK.GAME_PARAMETERS) on the sled.</summary>
        public static bool Rtpc(string name, float value)
        {
            try
            {
                var prop = typeof(Il2CppAK.GAME_PARAMETERS).GetProperty(name.ToUpperInvariant());
                if (prop == null || _root == null) return false;
                GameAudioManager.SetRTPCValue((uint)prop.GetValue(null), value, _root);
                return true;
            }
            catch { return false; }
        }

        static void EngineSound(bool on)
        {
            if (on == _engineLoop) return;
            _engineLoop = on;
            if (on)
            {
                Snd("Play_SndInvWhaleOilHeater_On_Ignite");
                foreach (var ev in EngineEvents.Split(','))
                {
                    if (ev.Trim().Length == 0) continue;
                    uint id = Snd(ev.Trim());
                    if (id != 0) _engineIds.Add(id);
                }
            }
            else
            {
                SlideSound(false);
                foreach (var id0 in _engineIds) { uint id = id0; StopId(ref id); }
                _engineIds.Clear();
                Snd("Play_SndInvWhaleOilHeater_Off");
            }
        }

        static void SlideSound(bool on)
        {
            if (on == _slideLoop) return;
            _slideLoop = on;
            if (on) _slideId = Snd("Play_InteractiveTravoisMovementLoop");
            else StopId(ref _slideId);
        }

        // ------------------------------------------------------------ model
        static Material _iron, _brass, _copper, _wood, _fire;

        static Material Mat(Color c, bool glow = false)
        {
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var m = new Material(probe.GetComponent<MeshRenderer>().sharedMaterial);
            UnityEngine.Object.Destroy(probe);
            _shaderInfo = m.shader != null ? m.shader.name + (m.shader.isSupported ? "" : " (non supportato)") : "nessuno";
            m.color = c;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", glow ? 0f : 0.35f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (glow && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * 2f);
            }
            return m;
        }

        static Transform Part(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);   // only the interaction zones have colliders
            go.transform.SetParent(_root.transform, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        // cylinder of given radius and length along an axis ('x', 'y' or 'z')
        static Transform Cyl(string name, Vector3 c, float radius, float length, char axis, Material mat)
        {
            var e = axis == 'x' ? new Vector3(0, 0, 90) : axis == 'z' ? new Vector3(90, 0, 0) : Vector3.zero;
            return Part(PrimitiveType.Cylinder, name, c, new Vector3(radius * 2, length / 2, radius * 2), e, mat);
        }

        static Transform Box(string name, Vector3 c, Vector3 size, Material mat, Vector3 euler = default)
            => Part(PrimitiveType.Cube, name, c, size, euler, mat);

        static TimedHoldInteraction Zone(string name, Vector3 center, Vector3 size, int layer, float hold, string what)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            go.transform.localPosition = center;
            go.layer = layer;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            var it = go.AddComponent<TimedHoldInteraction>();
            try
            {
                it.m_DefaultHoverText = new LocalizedString { m_LocalizationID = Lang.T("Slitta di Luca", "Luca's Sled") };
                it.m_DefaultHoldText = new LocalizedString { m_LocalizationID = Lang.T("Slitta di Luca", "Luca's Sled") };
                it.m_DefaultHoldTime = hold;
                it.HoldTime = hold;
                it.m_CanInteract = true;
                if (it.m_EventEntries == null)
                    it.m_EventEntries = new Il2CppSystem.Collections.Generic.List<InteractionEventEntry>();
                Action<BaseInteraction> done = _ => Act(what);
                it.AddEventCallback(InteractionEventType.HoldEnd, DelegateSupport.ConvertDelegate<UnityAction<BaseInteraction>>(done));
            }
            catch (Exception e) { _log?.Warning("interazione " + name + ": " + e.Message); }
            return it;
        }

        // borrow the game's own torch flame (sprite, core, sparks) and smoke
        static void BorrowFlame()
        {
            _fx = null; _smoke = null; _fxInfo = "sfera di riserva";
            try
            {
                var torch = GearItem.InstantiateGearItem("GEAR_Torch");
                if (torch == null) { _fxInfo = "torcia non trovata"; return; }
                var fx = torch.transform.Find("FX/TorchFlame");
                if (fx != null)
                {
                    var smoke = fx.Find("Smoke");
                    if (smoke != null)
                    {
                        smoke.SetParent(_root.transform, false);
                        smoke.localPosition = new Vector3(-0.10f, 0.90f, 0.60f);   // top of the chimney
                        smoke.localRotation = Quaternion.identity;
                        smoke.localScale = Vector3.one * 0.5f;
                        _smoke = smoke.gameObject;
                    }
                    fx.SetParent(_root.transform, false);
                    fx.localPosition = new Vector3(0f, 0.345f, 0.48f);            // on the burner, under the hot cylinder
                    fx.localRotation = Quaternion.identity;
                    fx.localScale = Vector3.one * 0.4f;
                    _fx = fx.gameObject;
                    _fxInfo = "fiamma della torcia" + (_smoke != null ? " + fumo" : "");
                }
                else _fxInfo = "la torcia non ha FX/TorchFlame";
                torch.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(torch.gameObject);
            }
            catch (Exception e) { _fxInfo = "errore fiamma: " + e.Message; }
        }

        static void SetFx(GameObject go, bool on)
        {
            if (go == null) return;
            if (go.activeSelf != on) go.SetActive(on);
            if (!on) return;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (!ps.gameObject.activeSelf) ps.gameObject.SetActive(true);
                if (!ps.isPlaying) ps.Play();
            }
        }

        static Material _gameMat;          // a material borrowed from a real object of the game, so the kit is drawn like the rest of the world
        static string _gameMatInfo = "";

        /// <summary>Borrow the material of a game object named in UserData/SlittaDiLuca/materiale.txt ("standard" = keep Unity's own).</summary>
        static readonly Dictionary<string, Texture2D> _kitTextures = new Dictionary<string, Texture2D>();

        /// <summary>A material drawn like the rest of the world, wearing one of the textures of the kit (a part of it: scale and offset).
        /// Used by the other machines of the mod. Falls back to a plain colour if the texture or the game material is missing.</summary>
        public static Material KitMat(Color col, string tex, Vector2 scale, Vector2 offset, Color plain)
        {
            try
            {
                if (_gameMat == null) BorrowMaterial();
                string file = Path.Combine(KitDir, tex);
                if (_gameMat != null && File.Exists(file))
                {
                    if (!_kitTextures.TryGetValue(tex, out var t2) || t2 == null)
                    {
                        t2 = new Texture2D(2, 2);
                        ImageConversion.LoadImage(t2, File.ReadAllBytes(file));
                        t2.wrapMode = TextureWrapMode.Repeat;
                        _kitTextures[tex] = t2;
                    }
                    var m = new Material(_gameMat);
                    m.color = col;
                    m.mainTexture = t2;
                    m.mainTextureScale = scale;
                    m.mainTextureOffset = offset;
                    return m;
                }
            }
            catch (Exception e) { _log?.Warning("materiale del kit " + tex + ": " + e.Message); }
            return Mat(plain);
        }

        static void BorrowMaterial()
        {
            _gameMat = null; _gameMatInfo = "standard";
            string want = "GEAR_JerrycanRusty";
            try
            {
                string f = Path.Combine(KitDir, "materiale.txt");
                if (File.Exists(f)) want = File.ReadAllText(f).Trim();
            }
            catch { }
            if (want.Length == 0 || want == "standard") return;
            try
            {
                var gi = GearItem.InstantiateGearItem(want);
                if (gi == null) { _gameMatInfo = want + " non trovato"; return; }
                Material src = null;
                foreach (var r in gi.GetComponentsInChildren<MeshRenderer>(true))
                    if (r != null && r.sharedMaterial != null) { src = r.sharedMaterial; break; }
                if (src != null)
                {
                    _gameMat = new Material(src);
                    var sh = _gameMat.shader;
                    var props = new List<string>();
                    for (int i = 0; i < sh.GetPropertyCount(); i++) props.Add(sh.GetPropertyName(i) + ":" + sh.GetPropertyType(i));
                    _gameMatInfo = want + " / " + sh.name + " coda " + _gameMat.renderQueue;
                    _log?.Msg("materiale del gioco: " + _gameMatInfo + " [" + string.Join(", ", props) + "] parole chiave " + string.Join(" ", _gameMat.shaderKeywords));
                    for (int i = 0; i < sh.GetPropertyCount(); i++)      // drop the donor's own maps: only our albedo goes back in
                        if (sh.GetPropertyType(i) == UnityEngine.Rendering.ShaderPropertyType.Texture) _gameMat.SetTexture(sh.GetPropertyName(i), null);
                }
                else _gameMatInfo = want + " senza materiale";
                gi.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(gi.gameObject);
            }
            catch (Exception e) { _gameMat = null; _gameMatInfo = "errore: " + e.Message; }
        }

        /// <summary>Diagnostics for the look of the sled: cameras and their effects; optionally move every drawn part to a layer.</summary>
        public static Dictionary<string, object> Debug(int layer, int shadows)
        {
            var d = new Dictionary<string, object>();
            var cams = new List<object>();
            foreach (var c in Camera.allCameras)
            {
                var comps = new List<string>();
                foreach (var k in c.gameObject.GetComponents<Component>()) if (k != null) comps.Add(k.GetIl2CppType().Name + ((k.TryCast<Behaviour>()?.enabled ?? true) ? "" : " (spento)"));
                cams.Add(new Dictionary<string, object> { ["name"] = c.name, ["depth"] = c.depth, ["mask"] = c.cullingMask, ["path"] = c.actualRenderingPath.ToString(),
                    ["clear"] = c.clearFlags.ToString(), ["near"] = c.nearClipPlane, ["far"] = c.farClipPlane, ["depthMode"] = c.depthTextureMode.ToString(), ["layer"] = c.gameObject.layer, ["components"] = comps });
            }
            d["cameras"] = cams;
            var layers = new Dictionary<string, object>();
            for (int i = 0; i < 32; i++) { var n = LayerMask.LayerToName(i); if (!string.IsNullOrEmpty(n)) layers[i.ToString()] = n; }
            d["layers"] = layers;
            if (_root != null)
            {
                var parts = new List<object>();
                foreach (var r in _root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (layer >= 0) r.gameObject.layer = layer;
                    if (shadows >= 0) r.shadowCastingMode = shadows > 0 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                    var mt = r.sharedMaterial;
                    parts.Add(r.name + ": livello " + r.gameObject.layer + ", " + (mt != null ? mt.shader.name + " coda " + mt.renderQueue : "senza materiale") + ", ombre " + r.shadowCastingMode + ", motion " + r.motionVectorGenerationMode);
                }
                d["parts"] = parts;
            }
            try
            {
                var gi = GearItem.InstantiateGearItem("GEAR_JerrycanRusty");
                if (gi != null)
                {
                    var rs = new List<string>();
                    foreach (var r in gi.GetComponentsInChildren<Renderer>(true)) rs.Add(r.name + ": " + r.GetIl2CppType().Name + " livello " + r.gameObject.layer + " ombre " + r.shadowCastingMode + " motion " + r.motionVectorGenerationMode + " maschera " + r.renderingLayerMask);
                    d["donor"] = rs;
                    gi.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(gi.gameObject);
                }
            }
            catch (Exception e) { d["donor"] = "errore: " + e.Message; }
            return d;
        }

        public static void Rebuild()
        {
            if (Riding || _root == null) return;
            PutOut(null);
            UnityEngine.Object.Destroy(_root);
            _root = null;      // the next frame builds it again from slitta.bin
        }

        static string KitDir => Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "SlittaDiLuca");

        static string ReadStr(BinaryReader r)
        {
            int n = r.ReadInt32();
            return System.Text.Encoding.UTF8.GetString(r.ReadBytes(n));
        }

        /// <summary>Build the sled from slitta.bin: every part is a mesh already placed in sled space, with its own texture.</summary>
        static bool LoadKit()
        {
            _kitWheels.Clear(); _kitWheelY.Clear(); _kitFly.Clear(); _kitRods.Clear(); _kitRodBase.Clear(); _kitRodKind.Clear(); _kitBelts.Clear(); _kitFlags.Clear(); _kitPlates.Clear();
            _kitMarker = null;
            string file = Path.Combine(KitDir, "slitta.bin");
            if (!File.Exists(file)) { _kitInfo = "nessun file: modello a primitive"; return false; }
            try
            {
                var textures = new Dictionary<string, Texture2D>();
                BorrowMaterial();
                int parts = 0, tris = 0;
                using (var r = new BinaryReader(File.OpenRead(file)))
                {
                    if (System.Text.Encoding.ASCII.GetString(r.ReadBytes(4)) != "SLK1") { _kitInfo = "formato sconosciuto"; return false; }
                    int count = r.ReadInt32();
                    for (int k = 0; k < count; k++)
                    {
                        string name = ReadStr(r), tex = ReadStr(r);
                        var col = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        var pivot = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        int anim = r.ReadInt32();
                        int nv = r.ReadInt32();
                        var pos = new Vector3[nv]; var nor = new Vector3[nv]; var uv = new Vector2[nv];
                        for (int i = 0; i < nv; i++) pos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        for (int i = 0; i < nv; i++) nor[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        for (int i = 0; i < nv; i++) uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                        int ni = r.ReadInt32();
                        var idx = new int[ni];
                        for (int i = 0; i < ni; i++) idx[i] = r.ReadInt32();

                        var mesh = new Mesh();
                        mesh.name = name;
                        if (nv > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                        mesh.vertices = pos;
                        mesh.normals = nor;
                        mesh.uv = uv;
                        mesh.triangles = idx;
                        mesh.RecalculateBounds();

                        Material mat;
                        if (_gameMat != null) { mat = new Material(_gameMat); mat.color = col; }
                        else mat = Mat(col);
                        if (tex.Length > 0)
                        {
                            if (!textures.TryGetValue(tex, out var t2))
                            {
                                t2 = new Texture2D(2, 2);
                                ImageConversion.LoadImage(t2, File.ReadAllBytes(Path.Combine(KitDir, tex)));
                                t2.wrapMode = TextureWrapMode.Repeat;
                                textures[tex] = t2;
                            }
                            mat.mainTexture = t2;
                        }
                        var go = new GameObject(name);
                        go.transform.SetParent(_root.transform, false);
                        go.transform.localPosition = pivot;
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var mr = go.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = mat;
                        if (anim == 1) _kitFly.Add(go.transform);
                        if (anim == 4) _kitBelts.Add(mat);
                        if (anim == 5 || anim == 7 || anim == 8) { _kitRods.Add(go.transform); _kitRodBase.Add(pivot); _kitRodKind.Add(anim); }
                        if (anim == 9) _kitFlags.Add(go.transform);
                        if (name.StartsWith("fornello")) { var b = mesh.bounds; _kitPlates.Add(new Vector3(b.center.x, b.max.y, b.center.z)); }
                        if (anim == 6)   // the gauge needle: turns about the axis of the dial, which faces the rider
                        {
                            go.GetComponent<MeshRenderer>().sharedMaterial = _fire;
                            _kitMarker = go.transform;
                        }
                        if (anim == 2) { _kitWheels.Add(go.transform); _kitWheelY.Add(pivot.y); }
                        parts++; tris += ni / 3;
                    }
                }
                _flywheel = null; _wheel = null; _rod = null; _flame = null; _needle = null;
                _kitInfo = parts + " pezzi, " + tris + " triangoli";
                return true;
            }
            catch (Exception e)
            {
                _kitInfo = "errore: " + e.Message;
                _log?.Error("slitta, kit: " + e);
                // drop whatever was half built and fall back to the primitives
                for (int i = _root.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_root.transform.GetChild(i).gameObject);
                _kitWheels.Clear(); _kitWheelY.Clear();
                return false;
            }
        }

        static void Build()
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
            _rideZones.Clear(); _prog.Clear(); _was.Clear();
            _engineLoop = false; _slideLoop = false; _slideId = 0; _engineIds.Clear();
            LoadBank("SteamTrain"); LoadBank("WhaleOilHeater");
            _root = new GameObject("SlittaDiLuca");
            _iron = Mat(new Color(0.20f, 0.22f, 0.24f));
            _brass = Mat(new Color(0.70f, 0.52f, 0.20f));
            _copper = Mat(new Color(0.62f, 0.33f, 0.18f));
            _wood = Mat(new Color(0.34f, 0.23f, 0.13f));
            _fire = Mat(new Color(1.0f, 0.55f, 0.12f), true);
            _dial = Mat(new Color(0.85f, 0.80f, 0.66f));
            _kit = LoadKit();
            RiderZ = _kit ? 1.0f : 0.7f;        // the kit has a board across the tails of the skids: the rider stands there
            if (_kit) goto lights;

            // runners (curled up at the front) and footboard
            foreach (float x in new[] { -0.22f, 0.22f })
            {
                Box("pattino", new Vector3(x, 0.03f, 0f), new Vector3(0.07f, 0.05f, 2.0f), _wood);
                Box("punta", new Vector3(x, 0.10f, 1.06f), new Vector3(0.07f, 0.05f, 0.28f), _wood, new Vector3(-38, 0, 0));
                Box("lama", new Vector3(x, 0.005f, 0f), new Vector3(0.03f, 0.012f, 2.0f), _iron);
                Cyl("montante", new Vector3(x, 0.17f, 0.45f), 0.018f, 0.26f, 'y', _iron);
                Cyl("montante", new Vector3(x, 0.17f, -0.25f), 0.018f, 0.26f, 'y', _iron);
            }
            Box("pedana", new Vector3(0, 0.08f, -0.70f), new Vector3(0.52f, 0.03f, 0.50f), _wood);
            Box("telaio", new Vector3(0, 0.29f, 0.25f), new Vector3(0.50f, 0.03f, 1.30f), _iron);
            // handlebar post (leaning back towards the rider), bar, and the fuel gauge sitting on top of the post
            Cyl("piantone", new Vector3(0, 0.62f, -0.38f), 0.024f, 1.06f, 'y', _iron).localEulerAngles = new Vector3(-8, 0, 0);
            Cyl("manubrio", new Vector3(0, 1.10f, -0.447f), 0.022f, 0.56f, 'x', _wood);
            foreach (float x in new[] { -0.29f, 0.29f })
                Part(PrimitiveType.Sphere, "puntale", new Vector3(x, 1.10f, -0.447f), Vector3.one * 0.06f, Vector3.zero, _brass);
            var gauge = new GameObject("manometro").transform;
            gauge.SetParent(_root.transform, false);
            gauge.localPosition = new Vector3(0, 1.20f, -0.47f);
            gauge.localEulerAngles = new Vector3(50, 0, 0);     // face tilted up towards the rider's eyes
            Cyl("cassa", Vector3.zero, 0.085f, 0.03f, 'z', _brass).SetParent(gauge, false);
            Cyl("quadrante", new Vector3(0, 0, -0.017f), 0.074f, 0.004f, 'z', _dial).SetParent(gauge, false);
            for (int i = 0; i < 5; i++)                          // empty (left, red) ... full (right)
            {
                float a = (120f - 60f * i) * Mathf.Deg2Rad;
                Box("tacca", new Vector3(-Mathf.Sin(a) * 0.058f, Mathf.Cos(a) * 0.058f, -0.021f), new Vector3(0.009f, 0.018f, 0.004f),
                    i == 0 ? _fire : _iron, new Vector3(0, 0, 120f - 60f * i)).SetParent(gauge, false);
            }
            _needle = new GameObject("perno").transform;
            _needle.SetParent(gauge, false);
            _needle.localPosition = new Vector3(0, 0, -0.024f);
            Box("ago", new Vector3(0, 0.026f, 0), new Vector3(0.009f, 0.056f, 0.004f), _fire).SetParent(_needle, false);
            // fuel tank with cap and feed pipe
            Part(PrimitiveType.Capsule, "serbatoio", new Vector3(0, 0.50f, -0.02f), new Vector3(0.24f, 0.19f, 0.24f), new Vector3(90, 0, 0), _copper);
            Cyl("tappo", new Vector3(0, 0.635f, -0.02f), 0.035f, 0.04f, 'y', _brass);
            Cyl("tubo", new Vector3(0.10f, 0.38f, 0.22f), 0.012f, 0.42f, 'z', _copper);
            // engine: hot cylinder (copper), cold finned cylinder (iron), burner with flame, chimney
            Cyl("cilindro caldo", new Vector3(0, 0.46f, 0.48f), 0.09f, 0.40f, 'z', _copper);
            Cyl("fascia", new Vector3(0, 0.46f, 0.30f), 0.097f, 0.03f, 'z', _brass);
            Cyl("fascia", new Vector3(0, 0.46f, 0.66f), 0.097f, 0.03f, 'z', _brass);
            Cyl("cilindro freddo", new Vector3(0, 0.46f, 0.82f), 0.085f, 0.26f, 'z', _iron);
            for (int i = 0; i < 6; i++)
                Cyl("aletta", new Vector3(0, 0.46f, 0.72f + i * 0.04f), 0.14f, 0.008f, 'z', _iron);
            Box("bruciatore", new Vector3(0, 0.325f, 0.48f), new Vector3(0.16f, 0.04f, 0.26f), _iron);
            _flame = Part(PrimitiveType.Sphere, "fiamma", new Vector3(0, 0.365f, 0.48f), new Vector3(0.07f, 0.06f, 0.18f), Vector3.zero, _fire);
            Cyl("camino", new Vector3(-0.10f, 0.66f, 0.60f), 0.025f, 0.42f, 'y', _iron);
            // flywheel on the right, studded drive wheel underneath
            _flywheel = Cyl("volano", new Vector3(0.27f, 0.50f, 0.20f), 0.20f, 0.035f, 'x', _brass);
            Box("raggio", Vector3.zero, new Vector3(0.9f, 1.3f, 0.12f), _iron).SetParent(_flywheel, false);
            Cyl("mozzo", new Vector3(0.20f, 0.50f, 0.20f), 0.03f, 0.16f, 'x', _iron);
            _rod = Cyl("biella", new Vector3(0.31f, 0.50f, 0.42f), 0.012f, 0.40f, 'z', _iron);
            Cyl("stelo del pistone", new Vector3(0.20f, 0.46f, 0.62f), 0.014f, 0.24f, 'x', _iron);
            _wheel = Cyl("ruota chiodata", new Vector3(0, 0.15f, 0.12f), 0.15f, 0.09f, 'x', _iron);
            for (int i = 0; i < 4; i++)
                Box("chiodi", Vector3.zero, new Vector3(1.12f, 0.9f, 0.10f), _iron, new Vector3(0, i * 45f, 0)).SetParent(_wheel, false);
            // front lantern: lit only while the engine runs
            Box("lanterna", new Vector3(0, 0.36f, 1.00f), new Vector3(0.09f, 0.12f, 0.09f), _brass);
        lights:
            var lampGo = new GameObject("luce lanterna");
            lampGo.transform.SetParent(_root.transform, false);
            lampGo.transform.localPosition = _kit ? new Vector3(0f, 0.47f, 0.90f) : new Vector3(0, 0.36f, 1.10f);
            _lamp = lampGo.AddComponent<Light>();
            _lamp.type = LightType.Point;
            _lamp.color = new Color(1f, 0.72f, 0.38f);
            _lamp.range = 9f;
            _lamp.intensity = 0f;

            var lg = new GameObject("bagliore");
            lg.transform.SetParent(_root.transform, false);
            lg.transform.localPosition = _kit ? new Vector3(0, 0.39f, 0.15f) : new Vector3(0, 0.40f, 0.48f);
            _light = lg.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.6f, 0.25f);
            _light.range = 4f;
            _light.intensity = 0f;

            BorrowFlame();
            if (_kit)
            {
                if (_fx != null)
                {
                    _fx.transform.localPosition = new Vector3(0f, 0.36f, 0.15f);      // on the burner, under the brass cylinder
                    _fx.transform.localScale = Vector3.one * 0.22f;                   // a small flame that stays under the cylinder
                }
                if (_smoke != null) _smoke.transform.localPosition = new Vector3(0.10f, 1.11f, 0.0f); // top of the stove pipe
            }

            int layer = -1;
            foreach (var n in new[] { "InteractiveProp", "Interactive", "Gear", "Container" })
            {
                layer = LayerMask.NameToLayer(n);
                if (layer >= 0) { _layerInfo = n + " (" + layer + ")"; break; }
            }
            if (layer < 0) { layer = 0; _layerInfo = "predefinito"; }
            // three separate ride zones leave the tank reachable in between
            if (_kit)
            {
                _rideZones.Add(Zone("zona pedana", new Vector3(0, 0.24f, -0.72f), new Vector3(0.60f, 0.24f, 0.36f), layer, 0.8f, "ride"));
                _rideZones.Add(Zone("zona manubrio", new Vector3(0, 1.20f, -0.60f), new Vector3(0.70f, 0.50f, 0.24f), layer, 0.8f, "ride"));
                // both stop below the cooking plates, which sit on top of the hot cylinder and must stay reachable
                _engineZone = Zone("zona motore", new Vector3(0, 0.50f, 0.36f), new Vector3(0.90f, 0.40f, 0.90f), layer, 1.5f, "engine");
                _fuelZone = Zone("zona serbatoio", new Vector3(0, 0.56f, -0.27f), new Vector3(0.38f, 0.52f, 0.18f), layer, 1.5f, "fuel");
                Galley.Build(_root.transform, _kitPlates, new Vector3(0f, 0.39f, 0.15f), _log);
            }
            else
            {
                _rideZones.Add(Zone("zona pedana", new Vector3(0, 0.10f, -0.70f), new Vector3(0.56f, 0.20f, 0.56f), layer, 0.8f, "ride"));
                _rideZones.Add(Zone("zona manubrio", new Vector3(0, 1.12f, -0.45f), new Vector3(0.68f, 0.34f, 0.22f), layer, 0.8f, "ride"));
                _engineZone = Zone("zona motore", new Vector3(0, 0.42f, 0.66f), new Vector3(0.50f, 0.60f, 0.86f), layer, 1.5f, "engine");
                _fuelZone = Zone("zona serbatoio", new Vector3(0, 0.52f, -0.02f), new Vector3(0.32f, 0.34f, 0.44f), layer, 1.5f, "fuel");
            }
            IgnorePlayer();
            _log?.Msg("slitta costruita: kit " + _kitInfo + ", materiale " + _gameMatInfo + ", livello " + _layerInfo + ", shader " + _shaderInfo + ", " + _fxInfo);
        }

        static void IgnorePlayer()
        {
            try
            {
                var player = GameManager.GetPlayerObject();
                if (player == null || _root == null) return;
                _cc = player.GetComponent<CharacterController>();
                if (_cc == null) return;
                foreach (var c in _root.GetComponentsInChildren<Collider>(true)) Physics.IgnoreCollision(_cc, c, true);
            }
            catch { }
        }

        static void Act(string what)
        {
            if (Time.unscaledTime - _lastAction < 0.6f) return;   // the event and the fallback poll may both fire
            _lastAction = Time.unscaledTime;
            try
            {
                if (what == "fuel") { if (!Riding) Refuel(); }
                else if (what == "engine" && !Riding) { if (Lit) PutOut(Lang.T("Hai spento la Slitta di Luca (" + L(Fuel) + " nel serbatoio).", "You shut down Luca's Sled (" + L(Fuel) + " in the tank).")); else Ignite(); }
                else if (Riding) Dismount(Lang.T("Sei sceso dalla Slitta di Luca (" + L(Fuel) + " nel serbatoio).", "You stepped off Luca's Sled (" + L(Fuel) + " in the tank)."));
                else Mount();
            }
            catch (Exception e) { _log?.Error("slitta, azione " + what + ": " + e); }
        }

        static float Ground(Vector3 p)
        {
            try
            {
                RaycastHit hit;
                if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out hit, 6f, ~0, QueryTriggerInteraction.Ignore)) return hit.point.y;
            }
            catch { }
            return p.y;
        }

        static void SetColliders(bool on)
        {
            if (_root == null) return;
            foreach (var c in _root.GetComponentsInChildren<Collider>(true)) c.enabled = on;
        }

        static void PlaceInWorld(Vector3 pos, float yaw)
        {
            if (_root == null) Build();
            _root.transform.SetParent(null, true);
            SetColliders(false);
            pos.y = Ground(pos);
            SetColliders(true);
            _root.transform.position = pos;
            _root.transform.rotation = Quaternion.Euler(0, yaw, 0);
            _pos = pos; _yaw = yaw; _exists = true;
            _scene = GameManager.m_ActiveScene ?? "";
            Save();
        }

        /// <summary>The sled stands somewhere in the world.</summary>
        public static bool Exists => _exists;

        /// <summary>The sled was just built (the recipe of Luca's notebook): it stands next to the player, tank empty.</summary>
        /// <summary>Lantern fuel in a jerry can, bottle or lantern (liters; 0 for anything else).</summary>
        public static float FuelIn(GearItem gi)
        {
            try
            {
                if (gi == null) return 0f;
                if (gi.m_KeroseneLampItem != null) return Math.Max(0f, gi.m_KeroseneLampItem.m_CurrentFuelLiters.ToQuantity(1f));
                var liq = gi.m_LiquidItem;
                if (liq == null) return 0f;
                Il2CppTLD.Gear.LiquidType kerosene = null;
                try { kerosene = Il2CppTLD.Gear.LiquidType.GetKerosene(); } catch { }
                var lt = liq.LiquidType;
                bool isKerosene = kerosene != null && lt != null ? lt.Pointer == kerosene.Pointer
                                : gi.name != null && gi.name.IndexOf("LampFuel", StringComparison.OrdinalIgnoreCase) >= 0;
                return isKerosene ? Math.Max(0f, liq.m_Liquid.ToQuantity(1f)) : 0f;
            }
            catch { return 0f; }
        }

        /// <summary>The work is done: the sled stands in front of the player, with the fuel that was in the jerry can and the
        /// lantern it was built from (up to 4 + 1 liters: the tank holds them all).</summary>
        public static void Built(float liters = 0f)
        {
            var pt = GameManager.GetPlayerTransform();
            if (pt == null) return;
            if (_root != null) { PutOut(null); UnityEngine.Object.Destroy(_root); _root = null; }
            Fuel = Mathf.Clamp(liters, 0f, TankLiters);
            var f = pt.forward; f.y = 0; f.Normalize();
            PlaceInWorld(pt.position + f * 1.8f, pt.eulerAngles.y);
            Save();
            if (Fuel > 0.01f)
                Say(Lang.T("La Slitta di Luca è pronta, davanti a te. Nel serbatoio c'è l'olio che era nella tanica e nella lanterna: " + L(Fuel) + ".",
                           "Luca's Sled is ready, in front of you. The tank holds the fuel that was in the jerry can and the lantern: " + L(Fuel) + "."));
            else
                Say(Lang.T("La Slitta di Luca è pronta, davanti a te. Il serbatoio è vuoto: versaci olio per lanterne.", "Luca's Sled is ready, in front of you. The tank is empty: pour lantern fuel into it."));
        }

        /// <summary>Take a picture with a temporary camera. mode "sled": 3/4 view of the sled; "view": what the player sees.</summary>
        public static string Photo(string mode, float angle, float dist, float height)
        {
            var main = GameManager.GetMainCamera();
            if (main == null) return null;
            if (mode == "screen")      // exactly what is on the screen, post effects included (written at the end of the frame)
            {
                var sp = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "slitta-screen.png");
                if (File.Exists(sp)) File.Delete(sp);
                ScreenCapture.CaptureScreenshot(sp);
                return sp;
            }
            if (mode != "view" && _root == null) return null;
            const int W = 1280, H = 720;
            var go = new GameObject("FotoSlitta");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(main);
            if (mode == "view")
            {
                go.transform.position = main.transform.position;
                go.transform.rotation = main.transform.rotation;
            }
            else
            {
                var t = _root.transform;
                var target = t.position + Vector3.up * 0.55f;
                var dir = Quaternion.Euler(0, t.eulerAngles.y + angle, 0) * Vector3.back;
                go.transform.position = target + dir * dist + Vector3.up * height;
                go.transform.LookAt(target);
                cam.fieldOfView = 45f;
            }
            var rt = new RenderTexture(W, H, 24);
            var prev = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            byte[] png = ImageConversion.EncodeToPNG(tex);
            UnityEngine.Object.Destroy(go);
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(tex);
            var path = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "slitta-" + mode + ".png");
            File.WriteAllBytes(path, png);
            return path;
        }

        // ------------------------------------------------------------ riding
        static void Bob(bool still)
        {
            try
            {
                var cam = GameManager.GetVpFPSCamera();
                if (cam == null) return;
                if (still && !_bobSaved) { _savedBob = cam.BobAmplitude; _bobSaved = true; cam.BobAmplitude = Vector4.zero; }
                else if (!still && _bobSaved) { cam.BobAmplitude = _savedBob; _bobSaved = false; }
            }
            catch { }
        }

        /// <summary>Light the burner with one match. The engine then needs time to warm up.</summary>
        public static bool Ignite()
        {
            if (Lit) return true;
            if (_root == null) return false;
            if (Fuel <= 0.001f) { Say(Lang.T("Slitta di Luca: serbatoio vuoto. Punta il serbatoio e versa olio per lanterne.", "Luca's Sled: the tank is empty. Point at the tank and pour lantern fuel.")); return false; }
            var inv = GameManager.GetInventoryComponent();
            GearItem matches = null;
            try { matches = inv.GetBestMatches(); } catch { }
            if (matches == null) { Say(Lang.T("Slitta di Luca: ti serve un fiammifero per accendere il bruciatore.", "Luca's Sled: you need a match to light the burner.")); return false; }
            try { inv.RemoveUnits(matches, 1); }
            catch (Exception e) { _log?.Warning("fiammifero: " + e.Message); }
            Lit = true;
            _lastWholeLiter = (int)Math.Ceiling(Fuel);
            EngineSound(true);
            Say(Lang.T("Hai acceso il bruciatore con un fiammifero: il rame si scalda… (" + L(Fuel) + " nel serbatoio)", "You lit the burner with a match: the copper is warming up… (" + L(Fuel) + " in the tank)"));
            return true;
        }

        public static void PutOut(string why)
        {
            if (!Lit) return;
            Lit = false;
            EngineSound(false);
            Save();
            if (why != null) Say(why);
        }

        public static void Dismount(string why)
        {
            if (!Riding) return;
            Riding = false;
            _hasLast = false;
            Bob(false);
            SlideSound(false);
            try
            {
                if (_root != null)
                {
                    var t = _root.transform;
                    PlaceInWorld(t.position, t.eulerAngles.y);   // it stays exactly where it stopped
                }
            }
            catch { }
            Save();
            if (why != null) Say(why);
        }


        static void Mount()
        {
            if (GameManager.GetPlayerTransform() == null) return;
            if (_root == null) Build();
            if (!Lit) { Say(Lang.T("Il motore è spento: punta il motore e accendilo con un fiammifero, poi sali.", "The engine is off: point at the engine and light it with a match, then step on.")); return; }
            _root.transform.SetParent(null, true);
            _heading = _root.transform.eulerAngles.y;   // keep pointing where it was parked; it glides under the rider
            IgnorePlayer();
            Riding = true;
            _hasLast = false;
            Bob(true);
            Say(Warm < 0.6f ? Lang.T("Sei sulla Slitta di Luca: il motore è ancora freddo, andrà piano finché non si scalda.", "You are on Luca's Sled: the engine is still cold, it will go slowly until it warms up.")
                            : Lang.T("Sei sulla Slitta di Luca.", "You are on Luca's Sled."));
        }

        /// <summary>Pour lantern fuel from the backpack into the tank. Returns the liters moved.</summary>
        public static float Refuel()
        {
            float room = TankLiters - Fuel;
            if (room <= 0.01f) { Say(Lang.T("Slitta di Luca: serbatoio già pieno (", "Luca's Sled: the tank is already full (") + L(Fuel) + ")."); return 0f; }
            float moved = 0f;
            Il2CppTLD.Gear.LiquidType kerosene = null;
            try { kerosene = Il2CppTLD.Gear.LiquidType.GetKerosene(); } catch { }
            var list = GameManager.GetInventoryComponent().m_Items;
            for (int i = 0; i < list.Count && room - moved > 0.001f; i++)
            {
                var entry = list[i];
                var gi = entry == null ? null : entry.m_GearItem;
                if (gi == null) continue;
                var liq = gi.m_LiquidItem;
                if (liq == null) continue;
                // lantern fuel in any container (bottles, jerry cans): recognised by the liquid, not by the container
                bool isKerosene;
                var lt = liq.LiquidType;
                if (kerosene != null && lt != null) isKerosene = lt.Pointer == kerosene.Pointer;
                else isKerosene = gi.name != null && gi.name.IndexOf("LampFuel", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!isKerosene) continue;
                float have = liq.m_Liquid.ToQuantity(1f);
                if (have <= 0.0005f) continue;
                float take = Math.Min(have, room - moved);
                liq.m_Liquid = ItemLiquidVolume.FromLiters(have - take);
                moved += take;
            }
            if (moved <= 0.0005f) { Say(Lang.T("Slitta di Luca: non hai olio per lanterne nello zaino.", "Luca's Sled: you have no lantern fuel in your backpack.")); return 0f; }
            Fuel += moved;
            Save();
            Snd("Play_SndActionRefuelLantern");
            Say(Lang.T("Slitta di Luca: versati " + L(moved) + " di olio per lanterne (" + L(Fuel) + " su " + L(TankLiters) + ").", "Luca's Sled: poured " + L(moved) + " of lantern fuel (" + L(Fuel) + " of " + L(TankLiters) + ")."));
            return moved;
        }

        static void Poll(TimedHoldInteraction it, string what)
        {
            if (it == null) return;
            var key = it.Pointer;
            _was.TryGetValue(key, out bool was);
            _prog.TryGetValue(key, out float prog);
            bool active = it.m_IsHoldActive;
            if (active) prog = it.NormalizedProgress;
            else if (was && prog >= 0.97f) Act(what);     // fallback if the game did not raise the event
            if (!active && !was) prog = 0f;
            _was[key] = active;
            _prog[key] = prog;
        }

        // Riding through a passage from one region to the next, the sled comes too: when the new region is there it stands
        // beside the rider, engine off. Into a building it does not follow: it waits outside, where the rider left it.
        static bool _travel;
        static string _travelFrom = "";
        static float _travelWait;

        static void Travel()
        {
            if (_travel) return;
            _travel = true; _travelFrom = _scene; _travelWait = 1.5f;
            if (_hasLast) { _pos = _lastPos; _yaw = _heading; }
        }

        static void Arrive()
        {
            string scene = GameManager.m_ActiveScene ?? "";
            if (scene == _travelFrom || scene.Length == 0) { _travel = false; return; }       // the same place after all
            var pt = GameManager.GetPlayerTransform();
            if (pt == null) return;
            _travelWait -= Time.unscaledDeltaTime;
            if (_travelWait > 0f) return;
            _travel = false;
            bool indoors = false;
            try { indoors = GameManager.GetWeatherComponent().IsIndoorEnvironment(); } catch { }
            if (indoors) { Say(Lang.T("La Slitta di Luca ti aspetta fuori.", "Luca's Sled is waiting for you outside.")); return; }
            if (_root != null) { UnityEngine.Object.Destroy(_root); _root = null; }
            var f = pt.forward; f.y = 0; f.Normalize();
            var r = new Vector3(f.z, 0, -f.x);
            PlaceInWorld(pt.position + r * 1.6f + f * 0.6f, pt.eulerAngles.y);
            Say(Lang.T("La Slitta di Luca è passata con te: riaccendi il motore.", "Luca's Sled came through with you: light the engine again."));
        }

        public static void OnUpdate(bool inGame)
        {
            if (!inGame)
            {
                if (Riding) Travel();
                if (Riding || Lit) { Riding = false; Lit = false; Warm = 0f; _hasLast = false; _bobSaved = false; _engineLoop = false; _slideLoop = false; Save(); }
                return;
            }
            // the sled lives in one scene: build it when the player is there and it is not yet in the world
            if (_travel) Arrive();
            string scene = GameManager.m_ActiveScene ?? "";
            if (_root == null && _exists && !Riding && scene == _scene) { Build(); PlaceInWorld(_pos, _yaw); }
            if (_root != null && !Riding && scene != _scene) { PutOut(null); UnityEngine.Object.Destroy(_root); _root = null; }

            // no keys of its own: the sled is built from Luca's notebook, and ridden, lit and refuelled by pointing at it

            if (_root == null) return;
            try
            {
                string rideText = Riding ? Lang.T("Scendi dalla slitta", "Step off the sled") : Lang.T("Sali sulla Slitta di Luca", "Step on Luca's Sled");
                foreach (var z in _rideZones)
                {
                    z.HoverText = rideText;
                    z.HoldText = Riding ? Lang.T("Scendo…", "Stepping off…") : Lang.T("Salgo…", "Stepping on…");
                    Poll(z, "ride");
                }
                if (_engineZone != null)
                {
                    _engineZone.HoverText = Riding ? rideText : Lit ? Lang.T("Spegni il motore", "Shut down the engine") : Lang.T("Accendi il motore (1 fiammifero)", "Start the engine (1 match)");
                    _engineZone.HoldText = Riding ? Lang.T("Scendo…", "Stepping off…") : Lit ? Lang.T("Spengo la fiamma…", "Putting out the flame…") : Lang.T("Accendo il bruciatore…", "Lighting the burner…");
                    Poll(_engineZone, Riding ? "ride" : "engine");
                }
                if (_fuelZone != null)
                {
                    // on the sled you can only get off: the tank is reachable when you stand next to it
                    if (_fuelZone.gameObject.activeSelf == Riding) _fuelZone.gameObject.SetActive(!Riding);
                    _fuelZone.HoverText = Lang.T("Versa olio per lanterne (" + L(Fuel) + " su " + L(TankLiters) + ")", "Pour lantern fuel (" + L(Fuel) + " of " + L(TankLiters) + ")");
                    _fuelZone.HoldText = Lang.T("Verso l'olio…", "Pouring the fuel…");
                    if (!Riding) Poll(_fuelZone, "fuel");
                }
            }
            catch { }

            Galley.Set(Lit);
            // engine life: it burns and warms up whenever it is lit, whether or not someone is riding
            float dt = Time.deltaTime;
            if (Lit)
            {
                Warm = Mathf.Clamp01(Warm + dt / Mathf.Max(1f, WarmupSeconds));
                Fuel -= (Riding && _moving ? LitersPerGameHourMoving : LitersPerGameHourIdle) * dt / RealSecondsPerGameHour;
                int whole = (int)Math.Ceiling(Fuel);
                if (whole < _lastWholeLiter && Fuel > 0f)
                {
                    _lastWholeLiter = whole;
                    Say(Lang.T("Slitta di Luca: restano " + L(Fuel) + " di olio.", "Luca's Sled: " + L(Fuel) + " of fuel left."));
                    Save();
                }
                if (Fuel <= 0f)
                {
                    Fuel = 0f;
                    PutOut(Lang.T("Slitta di Luca: olio finito, la fiamma si spegne.", "Luca's Sled: out of fuel, the flame goes out."));
                    if (Riding) Dismount(null);
                }
            }
            else Warm = Mathf.Max(0f, Warm - dt / 60f);          // the copper cools down in about a minute

            if (Lit)
            {
                Rtpc("FIREBLENDSTATE", 100f * Warm);
                Rtpc("STEAMTRAIN_BOILERTEMPERATURE", 100f * Warm);
                Rtpc("STEAMTRAIN_PSI", 100f * Warm); Rtpc("STEAMTRAIN_VOLUMEFUEL", 300f); Rtpc("STEAMTRAIN_VOLUMEWATER", 300f); Rtpc("STEAMTRAIN_FUELSPUTTER", 0f);
                Rtpc("TRAVOIS_WEIGHTRATIO", 0.5f);
            }
            try
            {
                var fat = GameManager.GetFatigueComponent();
                if (!Riding || fat == null) _fatigueHold = -1f;
                else if (_fatigueHold < 0f || fat.m_CurrentFatigue < _fatigueHold) _fatigueHold = fat.m_CurrentFatigue;
                else fat.m_CurrentFatigue = _fatigueHold;       // the engine does the work: riding does not tire you
            }
            catch { }

            float run = Lit ? 0.25f + 0.75f * Warm : 0f;
            bool pushing = Riding && Time.time - _lastMoveTime < 0.3f;
            float spin = 540f * run * (pushing ? 1.6f : 1f) * dt;
            _crank += spin;
            if (_flywheel != null) { if (_kit) _flywheel.Rotate(spin, 0f, 0f, Space.Self); else _flywheel.Rotate(0f, spin, 0f, Space.Self); }
            if (_kit)
            {
                foreach (var fw in _kitFly) if (fw != null) fw.Rotate(spin, 0f, 0f, Space.Self);
                float ca = _crank * Mathf.Deg2Rad;
                for (int i = 0; i < _kitRods.Count; i++)       // connecting rods follow the crank
                {
                    if (_kitRods[i] == null) continue;
                    // crank pin on the flywheel (turns with it), cross head sliding along the cylinder, rod held between the two
                    const float cr = 0.05f, rl = 0.42f;
                    float dy = -cr * Mathf.Sin(ca), dz = cr * Mathf.Cos(ca);
                    float reach = Mathf.Sqrt(rl * rl - dy * dy);
                    float back = dz - (rl - reach);
                    int kind = _kitRodKind[i];
                    if (kind == 7) _kitRods[i].localPosition = _kitRodBase[i] + new Vector3(0f, dy, dz);
                    else if (kind == 8) _kitRods[i].localPosition = _kitRodBase[i] + new Vector3(0f, 0f, back);
                    else
                    {
                        _kitRods[i].localPosition = _kitRodBase[i] + new Vector3(0f, dy * 0.5f, (dz + back) * 0.5f);
                        _kitRods[i].localRotation = Quaternion.AngleAxis(-Mathf.Atan2(dy, reach) * Mathf.Rad2Deg, Vector3.right);
                    }
                }
                _beltOffset = Mathf.Repeat(_beltOffset + spin / 360f * 0.5f, 1f);
                foreach (var bm in _kitBelts) if (bm != null) bm.mainTextureOffset = new Vector2(_beltOffset, 0f);
                float flut = pushing ? 1.8f : 1f;      // the ribbon flutters harder when the sled runs
                foreach (var fl in _kitFlags)
                    if (fl != null) fl.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 6.1f * flut) * 7f * flut, Mathf.Sin(Time.time * 4.3f * flut) * 14f * flut, Mathf.Sin(Time.time * 7.7f * flut) * 5f);
                if (_kitMarker != null)
                {
                    float level = Mathf.Clamp01(Fuel / Mathf.Max(0.1f, TankLiters));
                    _kitMarker.localRotation = Quaternion.AngleAxis((0.5f - level) * 240f, Vector3.forward);   // empty on the left (red), full on the right (green)
                }
                _wheelDrop = Mathf.MoveTowards(_wheelDrop, pushing ? 1f : 0f, dt * 5f);
                for (int i = 0; i < _kitWheels.Count; i++)
                {
                    var w = _kitWheels[i];
                    if (w == null) continue;
                    w.Rotate(spin * 0.8f, 0f, 0f, Space.Self);                    // always in gear with the flywheel
                    var wp = w.localPosition;
                    wp.y = _kitWheelY[i] + 0.02f * (1f - _wheelDrop);             // lifted when standing, biting the snow when you lean forward
                    w.localPosition = wp;
                }
            }
            if (_wheel != null)
            {
                _wheel.Rotate(0f, spin * 0.6f, 0f, Space.Self);                 // always in gear with the flywheel
                _wheelDrop = Mathf.MoveTowards(_wheelDrop, pushing ? 1f : 0f, dt * 5f);
                var wp = _wheel.localPosition;
                wp.y = 0.20f - 0.055f * _wheelDrop;                             // lifted when standing, biting the snow when leaning forward
                _wheel.localPosition = wp;
            }
            if (_rod != null)
            {
                float a = _crank * Mathf.Deg2Rad;
                _rod.localPosition = new Vector3(0.31f, 0.50f + 0.06f * Mathf.Sin(a), 0.42f + 0.06f * Mathf.Cos(a));
            }
            if (Lit) Rtpc("STEAMTRAIN_VELOCITY", (pushing ? 30f : 8f) * Warm);
            float flick = 0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 9f, 0.3f);
            SetFx(_fx, Lit);
            SetFx(_smoke, Lit && Warm > 0.3f);
            if (_flame != null)
            {
                _flame.gameObject.SetActive(Lit && _fx == null);
                _flame.localScale = new Vector3(0.09f, 0.08f * flick * (0.6f + Warm), 0.20f);
            }
            if (_light != null) _light.intensity = Lit ? (0.8f + 1.2f * Warm) * flick : 0f;
            if (_lamp != null) _lamp.intensity = Lit ? 1.4f : 0f;
            // the needle shows the oil left: far left (red mark) empty, far right full
            if (_needle != null) _needle.localEulerAngles = new Vector3(0, 0, 120f - 240f * Mathf.Clamp01(Fuel / Mathf.Max(0.1f, TankLiters)));
        }

        // After the game has moved the player this frame, replace that step with the sled's own:
        // only along the sled's heading (no sidestep), faster forward, slow in reverse. The step still goes through the
        // player's character controller, so collisions, slopes and the player's size are exactly the walking ones.
        public static void OnLateUpdate(bool inGame)
        {
            if (!Riding || !inGame) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) { _hasLast = false; return; }
            var player = GameManager.GetPlayerObject();
            if (player == null) return;
            if (_cc == null) _cc = player.GetComponent<CharacterController>();
            if (_cc == null) return;
            if (_root == null) { Travel(); Riding = false; Bob(false); return; }   // lost in a scene change: it comes along

            if (!Lit) { Dismount(null); return; }
            var pos = player.transform.position;
            _moving = false;
            if (_hasLast)
            {
                var d = pos - _lastPos;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > 0.0005f && dist < 12f * dt && _cc.enabled)   // ignore teleports and loading jumps
                {
                    var cam = GameManager.GetMainCamera();
                    var look = cam != null ? cam.transform.forward : player.transform.forward;
                    look.y = 0f;
                    if (look.sqrMagnitude < 0.0001f) look = player.transform.forward;
                    look.Normalize();
                    float f = Vector3.Dot(d, look);              // how much of the step went where the rider looks
                    _cc.Move(-d);                                // take the walking step back…
                    if (Mathf.Abs(f) > 0.0004f)
                    {
                        _moving = true;
                        float lookYaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                        _heading = Mathf.MoveTowardsAngle(_heading, lookYaw, TurnSpeed * dt);
                        var dir = Quaternion.Euler(0, _heading, 0) * Vector3.forward;
                        float boost = 1f + (SpeedMultiplier - 1f) * Warm * Warm;
                        bool throttle = false;                   // the sprint key opens the throttle (the rider himself never runs)
                        try { throttle = InputManager.GetSprintDown(GameManager.GetPlayerManagerComponent()); } catch { }
                        if (throttle) boost *= FullThrottle;
                        float step = f > 0f ? f * boost : f;     // …and give the sled's step instead
                        var move = dir * step;
                        if (_cc.isGrounded) move += Vector3.down * Mathf.Abs(step) * 0.7f;   // stay glued going downhill
                        _cc.Move(move);
                        if (step > 0f && dt > 0f) RunOver(player.transform.position, dir, step / dt);
                    }
                }
            }
            _lastPos = player.transform.position;
            _hasLast = true;
            _scene = GameManager.m_ActiveScene ?? _scene;   // the sled travels with the rider
            if (_moving) _lastMoveTime = Time.time;
            SlideSound(Time.time - _lastMoveTime < 0.5f);

            // the sled glides under the rider: footboard under the feet, nose along the heading
            var fwd = Quaternion.Euler(0, _heading, 0) * Vector3.forward;
            var target = _lastPos + fwd * RiderZ + Vector3.up * YOffset;
            var t = _root.transform;
            t.position = Vector3.Lerp(t.position, target, 1f - Mathf.Exp(-14f * dt));
            t.rotation = Quaternion.Euler(0, _heading, 0);
        }
    }
}
