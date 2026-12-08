// Luca's notebook. It lies in one place of the world (the helicopter workshop of the Forsaken Airfield, scene AirfieldRegion, of
// the DLC Tales from the Far Territory: on the middle shelf of a small metal rack, under a radio), drawn with the
// shape of the bunkers' own logbook. Point at it and hold: it is read. The first reading teaches the two
// recipes of this save (Progetti.Learn); it stays where it is and can be read again whenever the player passes by.
// It is not an object of the game: nothing is added to the save, nothing can be carried away.
//
// Where it lies: Scene / Pos / Yaw below. A file UserData\SlittaDiLuca\taccuino-posizione.txt with one line
// "scene|x|y|z|yaw" puts it somewhere else (to try it out, or if the place has to change).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppTLD.Interactions;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;

namespace SlittaDiLuca
{
    public static class Taccuino
    {
        // ---- where it lies: in the open workshop hangar of the Forsaken Airfield (the one with the helicopter), on the middle
        // shelf of the small metal rack between the lockers and the folded ladder, under the radio (OBJ_MetalShelfD_Prefab (1)
        // of the AirfieldRegion scene; chosen in game) ----
        public static string Scene = "AirfieldRegion";
        public static Vector3 Pos = new Vector3(110.18f, 161.05f, -578.35f);   // y is a guess: it is laid on the first surface found around it
        public static float Yaw = 150f;
        static readonly string[] Models = { "GEAR_Logbook_A01", "GEAR_BlueprintCard_BushcraftBow", "GEAR_BookC" };   // the first one the game has: the bunkers' logbook
        static string _shape = "box";
        static float _madeAt; static int _diag;

        public static string Title => Lang.T("Taccuino di Luca", "Luca's Notebook");
        static string[] Pages => Lang.It ? PagesIt : PagesEn;

        // The text of the notebook: what Luca wrote, page after page.
        static readonly string[] PagesEn =
        {
            "If you are reading this, I came through here before you. I spent a few winters in this workshop, working and waiting. "
          + "Then I found a way out: a sled. I am leaving you the plans, they may be of use to you too.\n\n"
          + "You cannot beat the cold, but you can stop walking through it.\n\n"
          + "THE SLED. You ride it standing. A Stirling engine: a flame heats the cylinder, the flywheel turns, the belt drives the runners. "
          + "You will need ten boards of reclaimed wood, twelve pieces of scrap metal for runners and frame, a mountaineering rope for the belt, "
          + "a storm lantern for the burner, a jerry can for the tank and two pieces of cured leather. Simple or quality tools.\n"
          + "Ten hours of work, and outdoors: it would fit through no door, and no workbench is big enough. I learned that too late.\n"
          + "Light it with a match, feed it lantern fuel, and it keeps whoever stands by it warm.",

            "THE GRAPPLE. Nothing to build: all you need in your backpack is a prybar and a mountaineering rope. Use the prybar: you tie the rope to its middle and the grapple is already in your hand. "
          + "Throw it high, at the edge of a wall, and the rope stays there until you come back for it. Aimed low, past a ledge, it lets the rope down so you can climb down.\n\n"
          + "THE EXPLOSIVE ARROW. A simple arrow and a flare. Empty the flare, put twenty-five grams of gunpowder in it and put the head of the flare back on, "
          + "then tie it under the point with a strip of cloth. When the arrow comes down, the head of the flare is the primer. "
          + "It goes off where it hits. Do not walk up to what you hit to see if it is dead: it is.",

            "THE DOG AND THE OWL. I was not alone in this valley. There is a robot dog, and there is a cybernetic owl. Where they come from, or from what time, I cannot explain. All I know is that since I found them I have learned to get along with them: they know the whistle of a spent casing, and I taught them to come when I blow into these two. You blow across the mouth of the casing.\n\n"
          + "A rifle casing, one long note: the dog comes; three short notes and it leaves. The dog carries a rifle on its back and shoots the animals that come close, but only if it has cartridges: point at it and hold, and the rifle cartridges go from your backpack into it.\n\n"
          + "A revolver casing, two short notes: the owl. It lands in front of you. Point at its head and hold, and you will see through its eyes; "
          + "point at its body and hold, and it flies away.\n\n"
          + "You could have done it from day one. Nobody told you, that's all.\n\n— L.",
        };

        static readonly string[] PagesIt =
        {
            "Se stai leggendo, sono passato di qui prima di te. Ho passato qualche inverno in questa officina, a lavorare e ad aspettare. "
          + "Poi ho trovato il modo di andarmene: con una slitta. Ti lascio il progetto, magari serve anche a te.\n\n"
          + "Il freddo non si batte, ma si può smettere di camminarci dentro a piedi.\n\n"
          + "LA SLITTA. Si guida in piedi. Un motore Stirling: una fiamma scalda il cilindro, il volano gira, la cinghia trascina i pattini. "
          + "Ti serviranno dieci assi di legno di recupero, dodici pezzi di ferraglia per pattini e telaio, una corda da alpinismo per la cinghia, "
          + "una lanterna antivento come bruciatore, una tanica come serbatoio e due pezzi di cuoio seccato. Attrezzi semplici o di qualità.\n"
          + "Dieci ore di lavoro, e all'aperto: da nessuna porta passerebbe, e nessun banco è abbastanza grande. Me ne sono accorto tardi.\n"
          + "Si accende con un fiammifero, beve olio per lanterne, e scalda chi le sta vicino.",

            "IL RAMPINO. Non si costruisce: basta avere nello zaino un piede di porco e una corda da alpinismo. Usa il piede di porco: leghi la corda al centro e il rampino è già in mano. "
          + "Si lancia in alto, sul bordo di una parete, e la corda resta lì finché non torni a riprenderla. Puntato in basso, oltre un ciglio, cala la corda per scendere.\n\n"
          + "LA FRECCIA ESPLOSIVA. Una freccia semplice e un bengala. Svuota il bengala, mettici venticinque grammi di polvere da sparo e rimetti la testa del bengala, "
          + "poi legalo sotto la punta con una striscia di panno. Quando la freccia cade, la testa del bengala fa da innesco. "
          + "Scoppia dove tocca. Non avvicinarti a ciò che hai colpito per vedere se è morto: lo è.",

            "IL CANE E IL GUFO. In questa valle non ero solo. C'è un cane robot, e c'è un gufo cibernetico. Da dove vengano, o da quale tempo, non lo so spiegare. So solo che da quando li ho trovati ho imparato a stare con loro: riconoscono il fischio di un bossolo vuoto, e gli ho insegnato a venire quando soffio in questi due. Si soffia di traverso sulla bocca del bossolo.\n\n"
          + "Con un bossolo di fucile, una nota lunga: il cane arriva; tre note brevi e se ne va. Il cane ha un fucile sulla schiena e spara agli animali che si avvicinano, ma solo se ha le cartucce: puntalo e tieni premuto, e le cartucce da fucile passano dal tuo zaino a lui.\n\n"
          + "Con un bossolo di revolver, due note brevi: il gufo. Si posa davanti a te. Punta la sua testa e tieni premuto, e vedrai con i suoi occhi; "
          + "punta il corpo e tieni premuto, e se ne va.\n\n"
          + "Lo avresti potuto fare dal primo giorno. Nessuno te l'aveva detto, tutto qui.\n\n— L.",
        };

        static GameObject _go;
        static TimedHoldInteraction _zone;
        static bool _was; static float _prog;
        static float _readAt = -10f;
        static MelonLogger.Instance _log;
        static string _info = "";

        public static bool Open { get; private set; }
        static int _page;

        public static void Init(MelonLogger.Instance log)
        {
            _log = log;
            try
            {
                string f = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "SlittaDiLuca", "taccuino-posizione.txt");
                if (!File.Exists(f)) return;
                var p = File.ReadAllText(f).Trim().Split('|');
                if (p.Length < 4) return;
                var inv = CultureInfo.InvariantCulture;
                Scene = p[0].Trim();
                Pos = new Vector3(float.Parse(p[1], inv), float.Parse(p[2], inv), float.Parse(p[3], inv));
                if (p.Length > 4) Yaw = float.Parse(p[4], inv);
                _log?.Msg("notebook: position from taccuino-posizione.txt, " + Scene + " " + Pos);
            }
            catch (Exception e) { _log?.Warning("taccuino-posizione.txt: " + e.Message); }
        }

        /// <summary>A save was loaded or left: the notebook of the previous region goes.</summary>
        public static void Reload()
        {
            Close();
            if (_go != null) { try { UnityEngine.Object.Destroy(_go); } catch { } }
            _go = null; _zone = null;
        }

        public static void OnUpdate(bool inGame)
        {
            if (!inGame) { Close(); return; }
            string scene = GameManager.m_ActiveScene ?? "";
            bool here = Scene.Length > 0 && scene == Scene;
            if (!here)
            {
                if (_go != null) { UnityEngine.Object.Destroy(_go); _go = null; _zone = null; }
                return;
            }
            if (_go == null) { Make(); _madeAt = Time.unscaledTime; _diag = 0; }
            if (_go != null && _diag < 3 && Time.unscaledTime - _madeAt > (_diag == 0 ? 3f : _diag == 1 ? 10f : 30f)) { _diag++; Check(); }
            if (_zone == null) return;
            if (Open) { Keys(); return; }
            _zone.HoverText = Title;
            _zone.HoldText = Lang.T("Leggo…", "Reading…");
            bool active = _zone.m_IsHoldActive;
            if (active) _prog = _zone.NormalizedProgress;
            else if (_was && _prog >= 0.97f) Read();
            if (!active && !_was) _prog = 0f;
            _was = active;
        }

        /// <summary>Writes to the log whether the notebook can be seen: its shape, where it is, what stands between the eye and it.</summary>
        /// <summary>The point laid on the first surface found from 30 cm above it down to 30 cm below (the shelf it is meant for).</summary>
        static Vector3 Lay(Vector3 p)
        {
            try
            {
                var hits = Physics.RaycastAll(p + Vector3.up * 0.3f, Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue; Vector3 at = p; string what = "";
                foreach (var h in hits)
                    if (h.collider != null && h.distance < best) { best = h.distance; at = h.point; what = h.collider.name; }
                if (best < float.MaxValue)
                {
                    _log?.Msg("notebook laid on " + what + " at height " + at.y.ToString("0.000", CultureInfo.InvariantCulture));
                    return new Vector3(p.x, at.y + 0.003f, p.z);
                }
                _log?.Msg("notebook: no surface between " + (p.y - 0.3f).ToString("0.00", CultureInfo.InvariantCulture) + " and " + (p.y + 0.3f).ToString("0.00", CultureInfo.InvariantCulture) + ", it stays where it is");
            }
            catch (Exception e) { _log?.Warning("notebook, laying down: " + e.Message); }
            return p;
        }

        /// <summary>Every surface met going down from 1.5 m above the point to 1 m below it: name and height.</summary>
        static string Surfaces(Vector3 p)
        {
            try
            {
                var hits = Physics.RaycastAll(p + Vector3.up * 1.5f, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore);
                var list = new List<string>();
                foreach (var h in hits)
                    if (h.collider != null && !h.collider.transform.IsChildOf(_go.transform))
                        list.Add(h.point.y.ToString("0.000", CultureInfo.InvariantCulture) + " " + h.collider.name);
                list.Sort((a, b) => -string.CompareOrdinal(a, b));
                return list.Count == 0 ? "none" : string.Join(", ", list);
            }
            catch (Exception e) { return e.Message; }
        }

        static int Layer => _go.transform.childCount > 0 ? _go.transform.GetChild(0).gameObject.layer : _go.layer;

        static void Check()
        {
            var inv = CultureInfo.InvariantCulture;
            string V(Vector3 v) => "(" + v.x.ToString("0.00", inv) + ", " + v.y.ToString("0.00", inv) + ", " + v.z.ToString("0.00", inv) + ")";
            var sb = new System.Text.StringBuilder("notebook, check " + _diag + ": shape " + _shape + ", position " + V(_go.transform.position)
                + ", active " + _go.activeInHierarchy);
            try
            {
                foreach (var r in _go.GetComponentsInChildren<Renderer>(true))
                {
                    var mt = r.sharedMaterial;
                    sb.Append("\n   " + r.name + ": enabled " + r.enabled + ", visible " + r.isVisible + ", layer " + r.gameObject.layer
                        + ", centre " + V(r.bounds.center) + ", size " + V(r.bounds.size) + ", " + (mt != null && mt.shader != null ? mt.shader.name : "without material"));
                }
            }
            catch (Exception e) { sb.Append("\n   shapes: " + e.Message); }
            try
            {
                sb.Append("\n   player " + V(GameManager.GetPlayerTransform().position));
                foreach (var cam in Camera.allCameras)
                {
                    if (cam == null || !cam.enabled) continue;
                    var c = cam.transform.position;
                    sb.Append("\n   camera " + cam.name + " " + V(c) + " looking " + V(cam.transform.forward) + ", distance " + Vector3.Distance(c, _go.transform.position).ToString("0.00", inv)
                        + ", sees the layer " + ((cam.cullingMask & (1 << Layer)) != 0));
                }
                var main = Camera.main;
                if (main != null)
                {
                    var from = main.transform.position;
                    var to = _go.transform.position + Vector3.up * 0.03f;
                    var dir = to - from;
                    RaycastHit hit;
                    if (Physics.Raycast(from, dir.normalized, out hit, dir.magnitude))
                        sb.Append("\n   between the eye and the notebook there is " + hit.collider.name + " at " + hit.distance.ToString("0.00", inv) + " m (notebook at " + dir.magnitude.ToString("0.00", inv) + ")");
                    else sb.Append("\n   nothing between the eye and the notebook");
                    if (Physics.Raycast(_go.transform.position + Vector3.up * 0.3f, Vector3.down, out hit, 2f))
                        sb.Append("\n   under the notebook: " + hit.collider.name + " at height " + hit.point.y.ToString("0.00", inv));
                }
            }
            catch (Exception e) { sb.Append("\n   camera: " + e.Message); }
            sb.Append("\n   surfaces on the notebook's vertical: " + Surfaces(_go.transform.position));
            _log?.Msg(sb.ToString());
        }

        static void Make()
        {
            GameObject src = null;
            try
            {
                _go = new GameObject("Taccuino di Luca");
                _go.transform.position = Lay(Pos);
                _go.transform.rotation = Quaternion.Euler(0f, Yaw, 0f);
                int layer = -1;
                foreach (var n in new[] { "InteractiveProp", "Interactive", "Gear", "Container" })
                {
                    layer = LayerMask.NameToLayer(n);
                    if (layer >= 0) break;
                }
                if (layer < 0) layer = 0;

                // the shape: the bunkers' logbook (or a blueprint card, or a book), its meshes and materials only
                int parts = 0;
                foreach (var model in Models)
                {
                if (parts > 0) break;
                src = null;
                try
                {
                    var gi = GearItem.InstantiateGearItem(model);
                    if (gi != null)
                    {
                        src = gi.gameObject;
                        var root = src.transform;
                        foreach (var mr in src.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            var mf = mr.GetComponent<MeshFilter>();
                            if (mf == null || mf.sharedMesh == null) continue;
                            if (System.Text.RegularExpressions.Regex.IsMatch(mr.name, "LOD[1-9]")) continue;   // the far versions of the same shape
                            var part = new GameObject("pagina");
                            part.transform.SetParent(_go.transform, false);
                            part.transform.localPosition = root.InverseTransformPoint(mr.transform.position);
                            part.transform.localRotation = Quaternion.Inverse(root.rotation) * mr.transform.rotation;
                            part.transform.localScale = mr.transform.lossyScale;
                            part.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                            var r = part.AddComponent<MeshRenderer>();
                            r.sharedMaterials = mr.sharedMaterials;
                            part.layer = layer;
                            parts++;
                        }
                        if (parts > 0) _shape = model;
                    }
                }
                catch (Exception e) { _log?.Warning("notebook, shape " + model + ": " + e.Message); }
                finally { try { if (src != null) GearManager.DestroyGearObject(src); } catch { try { UnityEngine.Object.Destroy(src); } catch { } } }
                }
                if (parts == 0)      // without the card: a small dark book
                {
                    var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    UnityEngine.Object.Destroy(b.GetComponent<Collider>());
                    b.transform.SetParent(_go.transform, false);
                    b.transform.localScale = new Vector3(0.15f, 0.025f, 0.21f);
                    b.transform.localPosition = new Vector3(0f, 0.0125f, 0f);
                    var m = b.GetComponent<MeshRenderer>().material;
                    m.color = new Color(0.22f, 0.14f, 0.09f);
                    b.layer = layer;
                }

                var zgo = new GameObject("zona taccuino");
                zgo.transform.SetParent(_go.transform, false);
                zgo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                zgo.layer = layer;
                zgo.AddComponent<BoxCollider>().size = new Vector3(0.35f, 0.15f, 0.40f);
                _zone = zgo.AddComponent<TimedHoldInteraction>();
                _zone.m_DefaultHoverText = new LocalizedString { m_LocalizationID = Title };
                _zone.m_DefaultHoldText = new LocalizedString { m_LocalizationID = Title };
                _zone.m_DefaultHoldTime = 1.2f;
                _zone.HoldTime = 1.2f;
                _zone.m_CanInteract = true;
                if (_zone.m_EventEntries == null) _zone.m_EventEntries = new Il2CppSystem.Collections.Generic.List<InteractionEventEntry>();
                Action<BaseInteraction> done = _ => Read();
                _zone.AddEventCallback(InteractionEventType.HoldEnd, DelegateSupport.ConvertDelegate<UnityAction<BaseInteraction>>(done));
                _info = "placed in " + Scene + " (" + parts + " shapes)";
                _log?.Msg("notebook " + _info);
            }
            catch (Exception e) { _log?.Error("notebook: " + e); }
        }

        static void Read()
        {
            if (Open || Time.unscaledTime - _readAt < 1f) return;
            _readAt = Time.unscaledTime;
            _prog = 0f; _was = false;
            Progetti.Learn();
            _page = 0;
            Open = true;
            try { var pm = GameManager.GetPlayerManagerComponent(); if (pm.GetControlMode() == PlayerControlMode.Normal) pm.SetControlMode(PlayerControlMode.Locked); } catch { }
        }

        static void Close()
        {
            if (!Open) return;
            Open = false;
            try { var pm = GameManager.GetPlayerManagerComponent(); if (pm != null && pm.GetControlMode() == PlayerControlMode.Locked) pm.SetControlMode(PlayerControlMode.Normal); } catch { }
            try { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; } catch { }
        }

        // ---- the pages, drawn over the game while it is read ----
        // Each page is a picture drawn by hand (UserData\SlittaDiLuca\taccuino\<it|en>\pagina-<n>.png, made by pagine.py),
        // in the language of the game. Space turns the page (on the last one it closes the notebook), Esc closes it: the
        // mouse stays with the view, there is nothing to click. Without the pictures the text above is shown instead.
        static readonly Dictionary<string, Texture2D[]> _pics = new Dictionary<string, Texture2D[]>();
        static Texture2D _dim;
        static GUIStyle _paper, _text, _head, _hint;

        static Texture2D[] Pictures()
        {
            string lang = Lang.It ? "it" : "en";
            if (_pics.TryGetValue(lang, out var have)) return have;
            var list = new List<Texture2D>();
            try
            {
                string dir = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "SlittaDiLuca", "taccuino", lang);
                for (int n = 1; n <= 20; n++)
                {
                    string f = Path.Combine(dir, "pagina-" + n + ".png");
                    if (!File.Exists(f)) break;
                    var t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                    if (!ImageConversion.LoadImage(t, File.ReadAllBytes(f))) break;
                    t.filterMode = FilterMode.Trilinear;
                    t.anisoLevel = 4;
                    t.wrapMode = TextureWrapMode.Clamp;
                    UnityEngine.Object.DontDestroyOnLoad(t);
                    t.hideFlags = HideFlags.HideAndDontSave;
                    list.Add(t);
                }
                _log?.Msg("notebook: " + list.Count + " drawn pages (" + lang + ")");
            }
            catch (Exception e) { _log?.Warning("notebook, drawn pages: " + e.Message); list.Clear(); }
            var arr = list.ToArray();
            _pics[lang] = arr;
            return arr;
        }

        static int PageCount { get { var p = Pictures(); return p.Length > 0 ? p.Length : Pages.Length; } }

        /// <summary>While the notebook is open: Space turns the page or, on the last one, closes it; Esc closes it.</summary>
        static void Keys()
        {
            if (Time.unscaledTime - _readAt < 0.3f) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (_page < PageCount - 1) _page++;
                else Close();
            }
        }

        public static void OnGUI()
        {
            if (!Open) return;
            if (_dim == null)
            {
                _dim = new Texture2D(1, 1); _dim.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.55f)); _dim.Apply();
                UnityEngine.Object.DontDestroyOnLoad(_dim); _dim.hideFlags = HideFlags.HideAndDontSave;
            }
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _dim);
            var pics = Pictures();
            if (pics.Length > 0)
            {
                var t = pics[Mathf.Clamp(_page, 0, pics.Length - 1)];
                float h = Screen.height * 0.94f, w = h * t.width / t.height;
                if (w > Screen.width * 0.94f) { w = Screen.width * 0.94f; h = w * t.height / t.width; }
                GUI.DrawTexture(new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h), t, ScaleMode.ScaleToFit);
                return;
            }

            // no pictures: the written pages
            if (_paper == null)
            {
                var bg = new Texture2D(1, 1); bg.SetPixel(0, 0, new Color(0.86f, 0.81f, 0.69f, 0.97f)); bg.Apply();
                _paper = new GUIStyle(GUI.skin.box) { normal = { background = bg } };
                _text = new GUIStyle(GUI.skin.label) { fontSize = 24, wordWrap = true, normal = { textColor = new Color(0.16f, 0.12f, 0.09f) } };
                _head = new GUIStyle(_text) { fontSize = 32, fontStyle = FontStyle.Bold };
                _hint = new GUIStyle(_text) { fontSize = 18, alignment = TextAnchor.MiddleRight };
            }
            float pw = Mathf.Min(1100f, Screen.width - 80f), ph = Mathf.Min(860f, Screen.height - 80f);
            float x = (Screen.width - pw) / 2f, y = (Screen.height - ph) / 2f;
            GUI.Box(new Rect(x, y, pw, ph), GUIContent.none, _paper);
            GUI.Label(new Rect(x + 50, y + 30, pw - 100, 44), Title + "  —  " + (_page + 1) + " / " + Pages.Length, _head);
            GUI.Label(new Rect(x + 50, y + 90, pw - 100, ph - 160), Pages[Mathf.Clamp(_page, 0, Pages.Length - 1)], _text);
            bool last = _page >= Pages.Length - 1;
            GUI.Label(new Rect(x + 50, y + ph - 56, pw - 100, 30),
                Lang.T(last ? "Spazio: chiudi il taccuino   ·   Esc: chiudi" : "Spazio: pagina successiva   ·   Esc: chiudi",
                       last ? "Space: close the notebook   ·   Esc: close" : "Space: next page   ·   Esc: close"), _hint);
        }

        public static Dictionary<string, object> Status() => new Dictionary<string, object> { ["scene"] = Scene, ["info"] = _info, ["open"] = Open };
    }
}
