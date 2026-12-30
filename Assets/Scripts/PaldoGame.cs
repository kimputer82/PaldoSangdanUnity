using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;

// 팔도상단의 화면과 진행. 장면에 아무것도 놓지 않아도 실행하면 스스로 화면을 만듭니다.
// 화면은 가로 1920 x 세로 1080 기준으로 좌표를 잡고, 상태가 바뀔 때마다 통째로 다시 그립니다.
public class PaldoGame : MonoBehaviour
{
    // ───────── 색 (오방색이 곧 다섯 가지 물건) ─────────
    static readonly Color32 BG = new Color32(236, 224, 200, 255);      // 한지색 (배경 그림이 없을 때)
    static readonly Color32 PANEL = new Color32(252, 247, 236, 255);   // 밝은 한지
    static readonly Color32 INK = new Color32(38, 33, 40, 255);        // 먹색
    static readonly Color32 MUTE = new Color32(112, 99, 86, 255);      // 흐린 먹
    static readonly Color32 LINE = new Color32(206, 189, 160, 255);    // 삼베색 테두리
    static readonly Color32 ACCENT = new Color32(124, 78, 44, 255);    // 밤색: 주요 버튼과 선택 표시
    static readonly Color32 GOLD = new Color32(217, 162, 27, 255);
    static readonly Color32 WHITE = new Color32(255, 255, 255, 255);
    static readonly Color32[] GC =
    {
        new Color32(47, 95, 168, 255), new Color32(194, 59, 46, 255), new Color32(217, 162, 27, 255),
        new Color32(251, 250, 244, 255), new Color32(43, 43, 48, 255), new Color32(169, 129, 47, 255)
    };
    static readonly string[] KEY = { "silk", "ginseng", "brass", "salt", "ink", "coin" };
    static readonly string[] GNAME = { "비단", "인삼", "유기", "소금", "먹", "엽전" };
    // 상권 그림 파일 이름 (Rules.PATRONS 와 같은 순서): patron-songsang 등
    static readonly string[] PKEY = { "songsang", "mansang", "naesang", "yusang", "gyeonggang", "sijeon", "bobusang" };
    const int NameMax = 8;   // 상단 이름 최대 글자 수

    static bool booted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (booted) return;
        booted = true;
        var go = new GameObject("PaldoGame");
        DontDestroyOnLoad(go);
        go.AddComponent<PaldoGame>();
    }

    // ───────── 상태 ─────────
    GameState S;
    int ver;
    string code;
    bool local, busy;
    string myId;
    readonly List<int> sel = new List<int>();
    int modalKind;          // 0 없음, 1 장터 패, 2 외상 패, 3 더미, 4 상권, 5 상단 정보
    int modalR, modalC;
    bool helpOpen;          // 게임 설명서 창

    string myName = "";
    string codeStr = "";
    int goalSel = 15;

    RectTransform stage;
    RawImage bgArt;
    GameObject toastGo;
    Text toastText;
    RectTransform toastX;
    bool toastSticky;
    float toastUntil;
    Font fMain, fTitle;
    Sprite sRound, sSmall, sCircle;
    readonly Dictionary<string, Texture> texCache = new Dictionary<string, Texture>();

    bool Online
    {
        get { return !string.IsNullOrEmpty(PaldoConfig.FirebaseUrl); }
    }

    void Start()
    {
        Application.runInBackground = true;
        fMain = Resources.Load<Font>("Fonts/Main");
        fTitle = Resources.Load<Font>("Fonts/Title");
        if (fMain == null) fMain = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Arial" }, 32);
        if (fTitle == null) fTitle = fMain;
        sRound = MakeRound(64, 18, true);
        sSmall = MakeRound(32, 8, true);
        sCircle = MakeRound(128, 64, false);

        myId = PlayerPrefs.GetString("paldo_id", "");
        if (myId == "")
        {
            myId = Guid.NewGuid().ToString("N").Substring(0, 8);
            PlayerPrefs.SetString("paldo_id", myId);
        }
        myName = PlayerPrefs.GetString("paldo_name_text", "");

        BuildCanvas();
        Render();
        StartCoroutine(PollLoop());
        string saved = PlayerPrefs.GetString("paldo_room", "");
        if (Online && saved != "") StartCoroutine(Join(saved, true));
    }

    void OnDestroy() { booted = false; }

    void Update()
    {
        if (toastGo != null && toastGo.activeSelf && Time.unscaledTime > toastUntil) toastGo.SetActive(false);
    }

    // ───────── 화면 바탕 만들기 ─────────
    void BuildCanvas()
    {
        if (Camera.main == null)
        {
            var cam = new GameObject("Main Camera", typeof(Camera));
            cam.tag = "MainCamera";
            cam.transform.SetParent(transform, false);
            var c = cam.GetComponent<Camera>();
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = BG;
        }
        if (EventSystem.current == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.transform.SetParent(transform, false);
#if ENABLE_INPUT_SYSTEM
            var mod = es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            mod.AssignDefaultActions();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        var cgo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cgo.transform.SetParent(transform, false);
        var canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var sc = cgo.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);
        sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var bg = new GameObject("Background", typeof(Image));
        bg.transform.SetParent(cgo.transform, false);
        var brt = (RectTransform)bg.transform;
        brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
        brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
        bg.GetComponent<Image>().color = BG;

        // 배경 그림: 화면 비율이 달라도 찌그러지지 않고 꽉 채웁니다
        var bgo = new GameObject("BackgroundArt", typeof(RawImage), typeof(AspectRatioFitter));
        bgo.transform.SetParent(cgo.transform, false);
        var art = (RectTransform)bgo.transform;
        art.anchorMin = Vector2.zero; art.anchorMax = Vector2.one;
        art.offsetMin = Vector2.zero; art.offsetMax = Vector2.zero;
        bgArt = bgo.GetComponent<RawImage>();
        bgArt.raycastTarget = false;
        bgArt.enabled = false;
        var fit = bgo.GetComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = 16f / 9f;

        var sgo = new GameObject("Stage", typeof(RectTransform));
        stage = (RectTransform)sgo.transform;
        stage.SetParent(cgo.transform, false);
        stage.anchorMin = stage.anchorMax = stage.pivot = new Vector2(0.5f, 0.5f);
        stage.sizeDelta = new Vector2(1920, 1080);

        var tgo = new GameObject("Toast", typeof(RectTransform));
        var trt = (RectTransform)tgo.transform;
        trt.SetParent(cgo.transform, false);
        trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 0f);
        trt.anchoredPosition = new Vector2(0, 40);
        trt.sizeDelta = new Vector2(1000, 70);
        var tim = tgo.AddComponent<Image>();
        tim.sprite = sRound; tim.type = Image.Type.Sliced; tim.color = INK;
        toastText = L(trt, 0, 0, 1000, 70, "", 28, WHITE, TextAnchor.MiddleCenter);
        // 닫기(x): 상자 어디를 눌러도 닫힙니다
        toastX = Box(trt, 0, 0, 44, 44, A(WHITE, 0.16f), sRound);
        for (int k = 0; k < 2; k++)
        {
            var bar = Box(toastX, 10, 20, 24, 4, WHITE);
            bar.pivot = new Vector2(0.5f, 0.5f);
            bar.anchoredPosition = new Vector2(22, -22);
            bar.localRotation = Quaternion.Euler(0, 0, k == 0 ? 45 : -45);
        }
        Click(trt, () => toastGo.SetActive(false));
        toastGo = tgo;
        toastGo.SetActive(false);
    }

    static Sprite MakeRound(int size, int rad, bool sliced)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = x + 0.5f, cy = y + 0.5f;
                float dx = Mathf.Max(0f, Mathf.Max(rad - cx, cx - (size - rad)));
                float dy = Mathf.Max(0f, Mathf.Max(rad - cy, cy - (size - rad)));
                float a = Mathf.Clamp01(rad - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        t.SetPixels32(px);
        t.Apply();
        var border = sliced ? new Vector4(rad, rad, rad, rad) : Vector4.zero;
        return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
    }

    // ───────── 그리기 도구 (x, y 는 부모의 왼쪽 위에서 잰 거리) ─────────
    static Color A(Color c, float a) { c.a = a; return c; }

    RectTransform R(Transform parent, string name, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    RectTransform Box(Transform p, float x, float y, float w, float h, Color c, Sprite spr = null)
    {
        var rt = R(p, "Box", x, y, w, h);
        var im = rt.gameObject.AddComponent<Image>();
        im.color = c;
        im.raycastTarget = false;
        if (spr != null)
        {
            im.sprite = spr;
            im.type = spr.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
        }
        return rt;
    }

    Text L(Transform p, float x, float y, float w, float h, string s, int size, Color col,
           TextAnchor anchor = TextAnchor.MiddleLeft, bool title = false, bool sentences = false)
    {
        var rt = R(p, "Text", x, y, w, h);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = title ? fTitle : fMain;
        t.fontSize = size;
        t.color = col;
        t.alignment = anchor;
        t.text = WrapWords(t.font, sentences ? SplitSentences(s) : s, size, w);
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;   // 줄바꿈은 WrapWords 가 단어 단위로 미리 넣습니다
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.lineSpacing = 1.15f;   // 한글은 기본 줄간격이 빽빽해서 조금 넓힘
        return t;
    }

    // 한글은 그냥 두면 글자 중간에서 줄이 바뀝니다. 낱말(띄어쓰기) 단위로만 바뀌도록 줄바꿈을 직접 넣습니다.
    readonly Dictionary<string, float> widthCache = new Dictionary<string, float>();

    float TextWidth(Font f, string s, int size)
    {
        string key = (f == fTitle ? "T" : "M") + size + ":" + s;
        float w;
        if (widthCache.TryGetValue(key, out w)) return w;
        f.RequestCharactersInTexture(s, size, FontStyle.Normal);
        w = 0f;
        CharacterInfo ci;
        foreach (char ch in s)
        {
            if (f.GetCharacterInfo(ch, out ci, size, FontStyle.Normal)) w += ci.advance;
            else w += size * (ch == ' ' ? 0.3f : 1f);
        }
        widthCache[key] = w;
        return w;
    }

    // 문장 단위 줄바꿈: 문장이 끝나는 곳(. ! ? 뒤의 띄어쓰기)에서 줄을 바꿉니다. 긴 문장은 그 안에서 낱말 단위로 다시 나뉩니다.
    static string SplitSentences(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        return s.Replace(". ", ".\n").Replace("! ", "!\n").Replace("? ", "?\n");
    }

    string WrapWords(Font f, string s, int size, float maxWidth)
    {
        if (string.IsNullOrEmpty(s) || s.IndexOf(' ') < 0 || f == null) return s;
        float limit = maxWidth * 0.98f;
        float space = TextWidth(f, " ", size);
        var sb = new System.Text.StringBuilder();
        var paras = s.Split('\n');
        for (int p = 0; p < paras.Length; p++)
        {
            if (p > 0) sb.Append('\n');
            float x = 0f;
            bool first = true;
            foreach (var word in paras[p].Split(' '))
            {
                float ww = TextWidth(f, word, size);
                if (!first && x + space + ww > limit)
                {
                    sb.Append('\n');
                    x = 0f;
                    first = true;
                }
                if (!first) { sb.Append(' '); x += space; }
                sb.Append(word);
                x += ww;
                first = false;
            }
        }
        return sb.ToString();
    }

    void Click(RectTransform rt, Action action)
    {
        var im = rt.GetComponent<Image>();
        im.raycastTarget = true;
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = im;
        b.onClick.AddListener(() => action());
    }

    RectTransform Btn(Transform p, float x, float y, float w, float h, string text, Color bg, Color fg, int size, bool enabled, Action action)
    {
        var rt = Box(p, x, y, w, h, enabled ? bg : A(bg, 0.35f), sRound);
        L(rt, 0, 0, w, h, text, size, fg, TextAnchor.MiddleCenter);
        if (enabled) Click(rt, action);
        return rt;
    }

    RectTransform Panel(Transform p, float x, float y, float w, float h)
    {
        Box(p, x, y, w, h, LINE, sRound);
        return Box(p, x + 2, y + 2, w - 4, h - 4, PANEL, sRound);
    }

    Texture Tex(string name)
    {
        Texture t;
        if (!texCache.TryGetValue(name, out t))
        {
            t = Resources.Load<Texture2D>("Art/" + name);
            texCache[name] = t;
        }
        return t;
    }

    // 그림을 칸에 꽉 차게 (넘치는 쪽은 잘라서) 그립니다. srcAspect 는 원본 그림의 가로/세로 비율
    void Art(Transform p, float x, float y, float w, float h, Texture t, float srcAspect)
    {
        var rt = R(p, "Art", x, y, w, h);
        var ri = rt.gameObject.AddComponent<RawImage>();
        ri.texture = t;
        ri.raycastTarget = false;
        float a = w / h;
        if (a > srcAspect) { float f = srcAspect / a; ri.uvRect = new Rect(0f, (1f - f) / 2f, 1f, f); }
        else { float f = a / srcAspect; ri.uvRect = new Rect((1f - f) / 2f, 0f, f, 1f); }
    }

    // 명성 깃발 아이콘. 그림이 없으면 아무것도 그리지 않고 false
    bool Fame(Transform p, float x, float y, float s)
    {
        var t = Tex("icon-fame");
        if (t == null) return false;
        Art(p, x, y, s, s, t, 1f);
        return true;
    }

    static Color OnGood(int g) { return (g == 2 || g == 3) ? (Color)INK : (Color)WHITE; }

    // 물건 색 동그라미(또는 네모)에 숫자를 적은 표시
    void Chip(Transform p, float x, float y, float w, float h, int g, string text, bool circle, bool dim, int size)
    {
        float al = dim ? 0.3f : 1f;
        var spr = circle ? sCircle : sSmall;
        if (!dim) Box(p, x - 4, y - 2, w + 8, h + 9, new Color(0f, 0f, 0f, 0.3f), spr);   // 그림 위에서도 떠 보이게 하는 그림자
        Color edge = g == 4 ? new Color(1f, 0.97f, 0.9f, dim ? 0.3f : 0.92f) : A(INK, dim ? 0.22f : 1f);
        Box(p, x - 3, y - 3, w + 6, h + 6, edge, spr);
        var rt = Box(p, x, y, w, h, A(GC[g], dim ? 0.32f : 1f), spr);
        L(rt, 0, 0, w, h, text, size, A(OnGood(g), dim ? 0.6f : 1f), TextAnchor.MiddleCenter);
    }

    // 짧은 알림. sticky 면 가운데에 크게 띄우고 x 를 누를 때까지 남습니다.
    void Toast(string msg, bool sticky = false)
    {
        const int size = 28;
        string text = WrapWords(fMain, SplitSentences(msg), size, sticky ? 760 : 900);
        var lines = text.Split('\n');
        float tw = 0f;
        foreach (var ln in lines) tw = Mathf.Max(tw, TextWidth(fMain, ln, size));
        float padX = 44f, padY = 30f, xw = 44f, gap = 24f;
        float textW = tw + 16f, textH = lines.Length * size * 1.5f;
        float w = padX + textW + gap + xw + 24f, h = Mathf.Max(textH + padY * 2f, 96f);
        var trt = (RectTransform)toastGo.transform;
        trt.sizeDelta = new Vector2(w, h);
        trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, sticky ? 0.5f : 0f);
        trt.anchoredPosition = new Vector2(0, sticky ? 0 : 40);
        var lrt = toastText.rectTransform;
        lrt.anchoredPosition = new Vector2(padX, -(h - textH) / 2f);
        lrt.sizeDelta = new Vector2(textW, textH);
        toastText.alignment = TextAnchor.MiddleLeft;
        toastText.text = text;
        toastX.anchoredPosition = new Vector2(w - 14f - xw, -14f);
        toastGo.SetActive(true);
        toastGo.transform.SetAsLastSibling();
        toastSticky = sticky;
        toastUntil = sticky ? float.MaxValue : Time.unscaledTime + 3.5f;
    }

    // ───────── 서버 (Firebase Realtime Database, REST 방식) ─────────
    // 저장 구조:  /paldo/rooms/<방 번호>/meta    { host, goal, phase("lobby"|"play"), t }
    //                                    /players { <내 id>: { name, t } }          ← 각자 자기 칸만 써서 동시에 들어와도 안 꼬임
    //                                    /game    { version, state("게임 상태 JSON 글자") }
    // 차례인 사람만 game 을 고치므로 충돌이 드뭅니다. 쓰기 직전에 version 을 한 번 더 확인합니다.
    string lobbySig = "";

    static string RoomUrl(string c, string sub)
    {
        return PaldoConfig.FirebaseUrl.TrimEnd('/') + "/paldo/rooms/" + c + sub + ".json";
    }

    IEnumerator Http(string method, string url, string body, Action<long, string> done)
    {
        using (var req = new UnityWebRequest(url, method))
        {
            if (body != null)
            {
                req.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(body));
                req.SetRequestHeader("Content-Type", "application/json");
            }
            req.downloadHandler = new DownloadHandlerBuffer();
            yield return req.SendWebRequest();
            done(req.responseCode, req.downloadHandler != null ? req.downloadHandler.text : "");
        }
    }

    static long Now() { return DateTimeOffset.UtcNow.ToUnixTimeSeconds(); }

    static Dictionary<string, object> Obj(string text)
    {
        try { return MiniJson.Parse(text) as Dictionary<string, object>; }
        catch (Exception) { return null; }
    }

    static object Get(Dictionary<string, object> d, string k)
    {
        object v;
        return d != null && d.TryGetValue(k, out v) ? v : null;
    }

    static string Str(object o) { return o == null ? "" : o.ToString(); }

    IEnumerator PollLoop()
    {
        var wait = new WaitForSecondsRealtime(1.5f);
        while (true)
        {
            yield return wait;
            if (!local && code != null && !busy) yield return Pull();
        }
    }

    IEnumerator Pull()
    {
        if (local || code == null) yield break;
        string c = code;
        long st = 0; string tx = null;
        if (S != null && S.phase != "lobby")
        {
            // 놀이 중에는 번호만 가볍게 확인하고, 바뀌었을 때만 전체를 받습니다
            yield return Http("GET", RoomUrl(c, "/game/version"), null, (a, b) => { st = a; tx = b; });
            if (st != 200 || code != c || busy) yield break;
            int v;
            if (!int.TryParse((tx ?? "").Trim(), out v) || v == ver) yield break;
        }
        yield return Http("GET", RoomUrl(c, ""), null, (a, b) => { st = a; tx = b; });
        if (st != 200 || code != c || busy) yield break;
        var room = Obj(tx);
        if (room == null)
        {
            if ((tx ?? "").Trim() == "null") { Toast("방이 사라졌어요."); Leave(); }
            yield break;
        }
        ApplyRoom(room);
    }

    void ApplyRoom(Dictionary<string, object> room)
    {
        var meta = Get(room, "meta") as Dictionary<string, object>;
        var game = Get(room, "game") as Dictionary<string, object>;
        if (meta == null) return;
        if (game != null && Str(Get(meta, "phase")) != "lobby")
        {
            int v = Convert.ToInt32(Get(game, "version"));
            if (S != null && S.phase != "lobby" && v == ver) return;
            GameState gs;
            try { gs = GameState.FromObj(MiniJson.Parse(Str(Get(game, "state")))); }
            catch (Exception) { return; }
            ver = v; S = gs; sel.Clear(); modalKind = 0;
            Render();
            return;
        }
        var lobby = new GameState { phase = "lobby", host = Str(Get(meta, "host")), goal = Convert.ToInt32(Get(meta, "goal")) };
        var pl = Get(room, "players") as Dictionary<string, object>;
        var rows = new List<KeyValuePair<long, PlayerState>>();
        if (pl != null)
        {
            foreach (var kv in pl)
            {
                var pd = kv.Value as Dictionary<string, object>;
                if (pd == null) continue;
                long t = Get(pd, "t") != null ? Convert.ToInt64(Get(pd, "t")) : 0;
                rows.Add(new KeyValuePair<long, PlayerState>(t, new PlayerState { id = kv.Key, name = Str(Get(pd, "name")) }));
            }
        }
        rows.Sort((x, y) => x.Key != y.Key ? x.Key.CompareTo(y.Key) : string.CompareOrdinal(x.Value.id, y.Value.id));
        string sig = lobby.host + "|" + lobby.goal;
        foreach (var r in rows) { lobby.players.Add(r.Value); sig += "|" + r.Value.id + ":" + r.Value.name; }
        if (S != null && S.phase == "lobby" && sig == lobbySig) return;   // 바뀐 게 없으면 다시 그리지 않음
        lobbySig = sig; S = lobby; ver = 0; sel.Clear(); modalKind = 0;
        Render();
    }

    void Push(GameState ns)
    {
        if (local) { S = ns; sel.Clear(); modalKind = 0; Render(); return; }
        if (busy) return;
        StartCoroutine(PushCo(ns));
    }

    IEnumerator PushCo(GameState ns)
    {
        busy = true;
        string c = code;
        long st = 0; string tx = null;
        bool starting = S != null && S.phase == "lobby";
        if (!starting)
        {
            yield return Http("GET", RoomUrl(c, "/game/version"), null, (a, b) => { st = a; tx = b; });
            int v;
            if (st != 200 || !int.TryParse((tx ?? "").Trim(), out v))
            {
                busy = false;
                Toast("연결이 불안정해요. 다시 눌러 주세요.");
                yield break;
            }
            if (v != ver)
            {
                busy = false;
                Toast("다른 친구가 먼저 움직였어요. 다시 해 보세요.");
                yield return Pull();
                yield break;
            }
        }
        int nv = ver + 1;
        var wrap = new Dictionary<string, object>();
        wrap["version"] = nv;
        wrap["state"] = ns.ToJson();
        yield return Http("PUT", RoomUrl(c, "/game"), MiniJson.Serialize(wrap), (a, b) => { st = a; tx = b; });
        if (st != 200)
        {
            busy = false;
            Toast("연결이 불안정해요. 다시 눌러 주세요.");
            yield break;
        }
        if (starting) yield return Http("PATCH", RoomUrl(c, "/meta"), "{\"phase\":\"play\"}", (a, b) => { });
        busy = false;
        S = ns; ver = nv; sel.Clear(); modalKind = 0;
        Render();
    }

    void Leave()
    {
        S = null; code = null; local = false; ver = 0; busy = false; lobbySig = "";
        codeStr = "";   // 나가면 적어 둔 방 번호도 지움
        sel.Clear(); modalKind = 0;
        PlayerPrefs.DeleteKey("paldo_room");
        Render();
    }

    IEnumerator CreateRoom()
    {
        long st = 0; string tx = null;
        for (int i = 0; i < 6; i++)
        {
            string c = UnityEngine.Random.Range(1000, 10000).ToString();
            yield return Http("GET", RoomUrl(c, "/meta"), null, (a, b) => { st = a; tx = b; });
            if (st != 200) break;
            var old = Obj(tx);
            // 12시간 안에 만들어진 방 번호는 쓰는 중으로 보고 건너뜁니다. 그보다 오래된 번호는 다시 씁니다.
            if (old != null && Get(old, "t") != null && Now() - Convert.ToInt64(Get(old, "t")) < 43200) continue;
            var meta = new Dictionary<string, object>();
            meta["host"] = myId; meta["goal"] = goalSel; meta["phase"] = "lobby"; meta["t"] = Now();
            var me = new Dictionary<string, object>();
            me["name"] = myName.Trim(); me["t"] = Now();
            var players = new Dictionary<string, object>();
            players[myId] = me;
            var room = new Dictionary<string, object>();
            room["meta"] = meta; room["players"] = players;
            yield return Http("PUT", RoomUrl(c, ""), MiniJson.Serialize(room), (a, b) => { st = a; tx = b; });
            if (st != 200) break;
            code = c; ver = 0; S = null; lobbySig = "";
            PlayerPrefs.SetString("paldo_room", c);
            yield return Pull();
            yield break;
        }
        Toast("서버에 연결하지 못했어요. 설정을 확인해 주세요.");
    }

    IEnumerator Join(string c, bool quiet)
    {
        long st = 0; string tx = null;
        yield return Http("GET", RoomUrl(c, ""), null, (a, b) => { st = a; tx = b; });
        if (st != 200) { if (!quiet) Toast("서버에 연결하지 못했어요."); yield break; }
        var room = Obj(tx);
        var meta = room != null ? Get(room, "meta") as Dictionary<string, object> : null;
        if (meta == null)
        {
            PlayerPrefs.DeleteKey("paldo_room");
            if (!quiet) Toast("그런 방이 없어요.");
            yield break;
        }
        var pl = Get(room, "players") as Dictionary<string, object>;
        bool inRoom = pl != null && pl.ContainsKey(myId);
        if (!inRoom)
        {
            if (quiet) yield break;
            if (Str(Get(meta, "phase")) != "lobby") { Toast("이미 시작한 방이에요."); yield break; }
            int count = pl != null ? pl.Count : 0;
            if (count >= 4) { Toast("방이 꽉 찼어요. (최대 4명)"); yield break; }
            string nm = myName.Trim();
            if (nm == "") { Toast("상단 이름을 적어 주세요."); yield break; }
            if (pl != null)
                foreach (var kv in pl)
                {
                    var pd = kv.Value as Dictionary<string, object>;
                    if (pd != null && Str(Get(pd, "name")) == nm) { nm = nm + (count + 1); break; }
                }
            var me = new Dictionary<string, object>();
            me["name"] = nm; me["t"] = Now();
            yield return Http("PUT", RoomUrl(c, "/players/" + myId), MiniJson.Serialize(me), (a, b) => { st = a; tx = b; });
            if (st != 200) { Toast("다시 한 번 눌러 주세요."); yield break; }
        }
        code = c; ver = 0; S = null; lobbySig = "";
        PlayerPrefs.SetString("paldo_room", c);
        yield return Pull();
    }

    // ───────── 행동 ─────────
    int MeIdx() { return local ? S.turn : S.players.FindIndex(p => p.id == myId); }
    bool MyTurn() { return S != null && S.phase == "play" && (local || S.Current.id == myId); }

    void Act(Func<GameState, string> fn)
    {
        if (!MyTurn()) { Toast("아직 내 차례가 아니에요."); return; }
        var ns = S.Clone();
        string err = fn(ns);
        if (err != null) { Toast(err); return; }
        Push(ns);
    }

    void StartLocal(int n)
    {
        local = true; code = null;
        var people = new List<PlayerState>();
        for (int i = 0; i < n; i++) people.Add(new PlayerState { id = "L" + i, name = (i + 1) + "번 상단" });
        S = Rules.NewGame(people, goalSel, "L0");
        Render();
    }

    void Again()
    {
        Push(Rules.NewGame(S.players, S.goal, S.host));
    }

    void ToggleStock(int g)
    {
        if (sel.Contains(g))
        {
            if (sel.Count == 1 && S.bank[g] >= Rules.PairNeed(S.Current)) sel.Add(g);
            else sel.RemoveAll(x => x == g);
        }
        else if (sel.Count == 2 && sel[0] == sel[1]) { sel.Clear(); sel.Add(g); }
        else if (sel.Count < Rules.MaxKinds(S.Current)) sel.Add(g);
        else Toast("물건은 " + Rules.MaxKinds(S.Current) + "개까지 고를 수 있어요.");
        Render();
    }

    // ───────── 다시 그리기 ─────────
    void Render()
    {
        if (toastSticky && toastGo != null && toastGo.activeSelf) toastGo.SetActive(false);
        for (int i = stage.childCount - 1; i >= 0; i--)
        {
            var ch = stage.GetChild(i).gameObject;
            ch.SetActive(false);
            Destroy(ch);
        }
        var back = Tex(S != null && S.phase != "lobby" ? "bg-board" : "bg-home");
        bgArt.texture = back;
        bgArt.enabled = back != null;
        if (S == null) Home();
        else if (S.phase == "lobby") Lobby();
        else { Game(); Modals(); }
        if (helpOpen) HelpSheet();
    }

    // ───────── 첫 화면 ─────────
    void Home()
    {
        // 제목 판: 배경 그림 위에서도 제목이 읽히게
        Box(stage, 97, 31, 806, 196, INK, sRound);
        Box(stage, 100, 34, 800, 190, A(PANEL, 0.95f), sRound);
        var seal = Tex("stamp");
        RectTransform stamp;
        if (seal != null)
        {
            stamp = R(stage, "Stamp", 120, 52, 156, 156);
            Art(stamp, 0, 0, 156, 156, seal, 1f);
            L(stamp, 0, 0, 156, 156, "팔도\n상단", 46, GC[1], TextAnchor.MiddleCenter, true);
        }
        else
        {
            stamp = Box(stage, 120, 55, 150, 150, GC[1], sRound);
            L(stamp, 0, 0, 150, 150, "팔도\n상단", 52, WHITE, TextAnchor.MiddleCenter, true);
        }
        stamp.localRotation = Quaternion.Euler(0, 0, 4);
        L(stage, 310, 52, 560, 92, "팔도상단", 78, INK, TextAnchor.MiddleLeft, true);
        L(stage, 314, 150, 570, 66, "물건을 떼어다 난전을 열고, 점포와 객주로 키워 조선 팔도에 이름을 떨치세요.", 22, MUTE, TextAnchor.UpperLeft);

        // 내 상단 이름 (직접 입력)
        var a = Panel(stage, 120, 280, 540, 230);
        L(a, 24, 14, 480, 50, "내 상단 이름", 38, INK, TextAnchor.MiddleLeft, true);
        NameInput(a, 24, 84, 488, 96);
        L(a, 24, 184, 488, 34, "눌러서 적으세요. " + NameMax + "글자까지", 20, MUTE);


        // 목표 명성
        var g = Panel(stage, 120, 530, 540, 210);
        L(g, 24, 14, 480, 50, "목표 명성", 38, INK, TextAnchor.MiddleLeft, true);
        int[] goals = { 10, 15, 18 };
        string[] hint = { "짧게", "보통", "길게" };
        for (int i = 0; i < 3; i++)
        {
            int gv = goals[i];
            bool on = goalSel == gv;
            Btn(g, 24 + i * 166, 84, 156, 96, gv + "\n" + hint[i], on ? (Color)ACCENT : (Color)WHITE, on ? (Color)WHITE : (Color)INK, 28, true, () => { goalSel = gv; Render(); });
        }

        // 한 기기로 연습
        var d = Panel(stage, 120, 760, 540, 250);
        L(d, 24, 14, 480, 50, "한 기기로 연습", 38, INK, TextAnchor.MiddleLeft, true);
        L(d, 24, 64, 480, 36, "기기 하나를 돌려 가며 합니다.", 24, MUTE);
        for (int i = 0; i < 3; i++)
        {
            int n = i + 2;
            Btn(d, 24 + i * 166, 120, 156, 96, n + "명", WHITE, INK, 34, true, () => StartLocal(n));
        }

        // 방 만들기
        var c = Panel(stage, 690, 280, 540, 230);
        L(c, 24, 14, 480, 50, "방 만들기", 38, INK, TextAnchor.MiddleLeft, true);
        L(c, 24, 64, 480, 36, Online ? "모둠에서 한 명만 만듭니다." : "실시간 대전은 아직 꺼져 있습니다.", 24, MUTE);
        Btn(c, 24, 114, 488, 90, "방 만들기", ACCENT, WHITE, 34, Online, () =>
        {
            if (myName.Trim() == "") { Toast("상단 이름을 적어 주세요."); return; }
            StartCoroutine(CreateRoom());
        });

        // 놀이 방법 (짧게). 자세한 내용은 설명서 창에서
        var n2 = Panel(stage, 690, 530, 540, 480);
        L(n2, 24, 14, 480, 50, "놀이 방법", 38, INK, TextAnchor.MiddleLeft, true);
        L(n2, 24, 66, 490, 34, "내 차례에 셋 중 하나를 합니다.", 24, MUTE);
        string[] actName = { "물건 떼기", "패 구입하기", "외상" };
        string[] actDesc =
        {
            "창고에서 물건을 가져옵니다.",
            "물건을 내고 패를 구입해 명성을 얻습니다.",
            "패 1장을 찜하고 엽전 1개를 받습니다."
        };
        for (int i = 0; i < 3; i++)
        {
            float y = 118 + i * 88;
            var num = Box(n2, 24, y + 6, 48, 48, ACCENT, sCircle);
            L(num, 0, 0, 48, 48, (i + 1).ToString(), 28, WHITE, TextAnchor.MiddleCenter);
            L(n2, 88, y, 420, 38, actName[i], 32, INK, TextAnchor.MiddleLeft, true);
            L(n2, 88, y + 40, 420, 32, actDesc[i], 21, MUTE, TextAnchor.MiddleLeft);
        }
        Btn(n2, 24, 392, 488, 68, "게임 설명서 보기", WHITE, INK, 28, true, () => { helpOpen = true; Render(); });

        // 방 들어가기
        var b = Panel(stage, 1260, 280, 540, 730);
        L(b, 24, 14, 480, 50, "방 들어가기", 38, INK, TextAnchor.MiddleLeft, true);
        for (int i = 0; i < 4; i++)
        {
            Box(b, 24 + i * 124, 80, 114, 120, INK, sRound);
            Box(b, 27 + i * 124, 83, 108, 114, WHITE, sRound);
            L(b, 24 + i * 124, 80, 114, 120, i < codeStr.Length ? codeStr.Substring(i, 1) : "", 72, INK, TextAnchor.MiddleCenter, true);
        }
        string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "지움", "0", "들어가기" };
        for (int i = 0; i < 12; i++)
        {
            string k = keys[i];
            float x = 24 + (i % 3) * 166, y = 224 + (i / 3) * 120;
            if (k == "지움")
                Btn(b, x, y, 156, 108, k, PANEL, INK, 30, true, () => { if (codeStr.Length > 0) codeStr = codeStr.Substring(0, codeStr.Length - 1); Render(); });
            else if (k == "들어가기")
                Btn(b, x, y, 156, 108, k, ACCENT, WHITE, 30, Online && codeStr.Length == 4, () =>
                {
                    if (myName.Trim() == "") { Toast("상단 이름을 적어 주세요."); return; }
                    StartCoroutine(Join(codeStr, false));
                });
            else
                Btn(b, x, y, 156, 108, k, WHITE, INK, 46, true, () => { if (codeStr.Length < 4) codeStr += k; Render(); });
        }
    }

    // 상단 이름을 직접 적는 칸. 적는 동안에는 화면을 다시 그리지 않습니다(커서가 사라지지 않게).
    // 웹 빌드에서는 유니티 입력 칸이 한글 조합을 받지 못하므로, 그 자리에 브라우저의 입력 칸을 겹쳐 띄웁니다(PaldoInput.jslib).
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern void PaldoOpenInput(string go, string value, int maxLen, float x, float y, float w, float h);
#endif
    Text webNameText;

    void NameInput(Transform p, float x, float y, float w, float h)
    {
        Box(p, x - 3, y - 3, w + 6, h + 6, INK, sRound);
        var rt = Box(p, x, y, w, h, WHITE, sRound);
        var im = rt.GetComponent<Image>();
        im.raycastTarget = true;
#if UNITY_WEBGL && !UNITY_EDITOR
        bool empty = string.IsNullOrEmpty(myName);
        webNameText = L(rt, 20, 0, w - 40, h, empty ? "눌러서 적기" : myName, empty ? 40 : 44,
                        empty ? A(MUTE, 0.55f) : (Color)INK, TextAnchor.MiddleLeft, !empty);
        Click(rt, () =>
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);   // 화면 픽셀 좌표: 0 왼쪽 아래, 1 왼쪽 위, 2 오른쪽 위
            float fx = c[0].x / Screen.width, fy = 1f - c[1].y / Screen.height;
            float fw = (c[2].x - c[0].x) / Screen.width, fh = (c[1].y - c[0].y) / Screen.height;
            WebGLInput.captureAllKeyboardInput = false;   // 글쇠가 브라우저 입력 칸으로 가도록
            PaldoOpenInput(gameObject.name, myName, NameMax, fx, fy, fw, fh);
        });
#else
        var ph = L(rt, 20, 0, w - 40, h, "예: 한강 상단", 40, A(MUTE, 0.55f), TextAnchor.MiddleLeft);
        var tx = L(rt, 20, 0, w - 40, h, "", 44, INK, TextAnchor.MiddleLeft, true);
        tx.supportRichText = false;
        tx.horizontalOverflow = HorizontalWrapMode.Overflow;
        var f = rt.gameObject.AddComponent<InputField>();
        f.targetGraphic = im;
        f.textComponent = tx;
        f.placeholder = ph;
        f.lineType = InputField.LineType.SingleLine;
        f.characterLimit = NameMax;
        f.text = myName;
        f.onValueChanged.AddListener(v =>
        {
            myName = v;
            PlayerPrefs.SetString("paldo_name_text", v);
        });
#endif
    }

    // 브라우저 입력 칸이 보내는 신호 (PaldoInput.jslib 에서 SendMessage 로 부름)
    public void OnWebNameChanged(string v)
    {
        if (v == null) v = "";
        if (v.Length > NameMax) v = v.Substring(0, NameMax);
        myName = v;
        PlayerPrefs.SetString("paldo_name_text", v);
    }

    public void OnWebNameDone(string v)
    {
        OnWebNameChanged(v);
#if UNITY_WEBGL && !UNITY_EDITOR
        WebGLInput.captureAllKeyboardInput = true;
#endif
        if (S == null) Render();
    }

    // ───────── 대기실 ─────────
    void Lobby()
    {
        bool host = S.host == myId;
        L(stage, 120, 60, 600, 100, "팔도상단", 80, INK, TextAnchor.MiddleLeft, true);
        Btn(stage, 1620, 80, 180, 64, "나가기", PANEL, INK, 28, true, Leave);
        var p = Panel(stage, 120, 200, 1680, 760);
        L(p, 60, 40, 900, 44, "친구들에게 이 번호를 알려 주세요  ·  목표 명성 " + S.goal, 30, MUTE);
        L(p, 60, 90, 900, 260, code ?? "", 240, INK, TextAnchor.MiddleLeft, true);
        for (int i = 0; i < S.players.Count; i++)
        {
            var pl = S.players[i];
            var chip = Box(p, 60 + i * 400, 400, 380, 90, WHITE, sRound);
            L(chip, 0, 0, 380, 90, pl.name + (pl.id == S.host ? " · 방장" : ""), 32, INK, TextAnchor.MiddleCenter);
        }
        if (host)
        {
            bool ok = S.players.Count >= 2;
            Btn(p, 60, 560, 520, 110, "놀이 시작 (" + S.players.Count + "명)", ACCENT, WHITE, 40, ok, () => Push(Rules.NewGame(S.players, S.goal, S.host)));
            if (!ok) L(p, 600, 560, 600, 110, "2명부터 시작할 수 있어요.", 28, MUTE);
        }
        else L(p, 60, 560, 900, 110, "방장이 시작하기를 기다리는 중입니다.", 32, MUTE);
    }

    // ───────── 놀이판 ─────────
    void Game()
    {
        int me = MeIdx();
        PlayerState P = me >= 0 ? S.players[me] : null;
        var cur = S.Current;
        bool mine = MyTurn(), on = mine && !S.pend && S.phase == "play";

        // 상황판
        L(stage, 20, 8, 300, 64, "팔도상단", 54, INK, TextAnchor.MiddleLeft, true);
        var c1 = Box(stage, 320, 18, 150, 44, PANEL, sRound);
        L(c1, 0, 0, 150, 44, code != null ? "방 " + code : "연습", 24, INK, TextAnchor.MiddleCenter);
        var c2 = Box(stage, 480, 18, 220, 44, PANEL, sRound);
        if (Fame(c2, 12, 4, 36)) L(c2, 56, 0, 160, 44, "목표 명성 " + S.goal, 24, INK, TextAnchor.MiddleLeft);
        else L(c2, 0, 0, 220, 44, "목표 명성 " + S.goal, 24, INK, TextAnchor.MiddleCenter);
        if (S.final)
        {
            var c3 = Box(stage, 930, 18, 160, 44, GOLD, sRound);
            L(c3, 0, 0, 160, 44, "마지막 바퀴", 24, INK, TextAnchor.MiddleCenter);
        }
        if (!local && S.host == myId && !mine && S.phase == "play")
            Btn(stage, 1100, 14, 220, 52, "차례 넘기기 (방장)", PANEL, INK, 20, true, () => { var ns = S.Clone(); Rules.ForceSkip(ns); Push(ns); });
        if (S.fair >= 0 && S.fair < 5)
        {
            // 오늘의 장날: 이 물건의 패는 값이 1개 쌉니다
            var cf = Box(stage, 710, 18, 210, 44, GOLD, sRound);
            Chip(cf, 10, 6, 32, 32, S.fair, "", true, false, 18);
            L(cf, 52, 0, 154, 44, "장날 " + Rules.GOODS[S.fair], 24, INK, TextAnchor.MiddleLeft);
            string fg = Rules.GOODS[S.fair];
            Click(cf, () => Toast("오늘의 장날은 " + fg + "! " + fg + " 패(난전, 점포, 객주)를 살 때 값이 1개 쌉니다. 그 패에서 가장 많이 내야 하는 물건이 1개 줄어듭니다. 노란 '장날 -1' 딱지가 붙은 패가 할인되는 패입니다. 장날 물건은 한 바퀴가 돌 때마다 바뀝니다.", true));
        }
        string turnText = S.phase != "play" ? "놀이 끝" : (local ? cur.name + " 차례" : (mine ? "내 차례예요!" : cur.name + " 차례"));
        var tp = Box(stage, 1330, 10, 300, 60, (mine && !local) ? (Color)GOLD : (Color)PANEL, sRound);
        L(tp, 0, 0, 300, 60, turnText, 30, INK, TextAnchor.MiddleCenter, true);
        Btn(stage, 1640, 12, 120, 56, "설명서", PANEL, INK, 24, true, () => { helpOpen = true; Render(); });
        Btn(stage, 1770, 12, 130, 56, "나가기", PANEL, INK, 24, true, Leave);

        // 상권
        L(stage, 20, 80, 96, 100, "상권", 38, INK, TextAnchor.MiddleCenter, true);
        for (int i = 0; i < S.patrons.Count; i++)
        {
            int id = S.patrons[i];
            var edge = Box(stage, 120 + i * 240, 80, 232, 100, INK, sSmall);
            var pt = Box(edge, 3, 3, 226, 94, WHITE);
            var pic = Tex("patron-" + PKEY[id]);
            var req = Rules.PATRON_REQ[id];
            if (pic != null)
            {
                Art(pt, 0, 0, 226, 94, pic, 2f);
                Box(pt, 0, 0, 226, 40, A(INK, 0.62f));   // 이름이 읽히게 위쪽만 어둡게
            }
            L(pt, 12, 1, 210, 38, Rules.PATRONS[id], 26, pic != null ? (Color)WHITE : (Color)INK, TextAnchor.MiddleLeft, true);
            float px = 12;
            for (int gg = 0; gg < 5; gg++)
            {
                if (req[gg] == 0) continue;
                Chip(pt, px + 2, 54, 28, 28, gg, req[gg].ToString(), false, P != null && P.bon[gg] >= req[gg], 20);
                px += 36;
            }
            Click(edge, () => { modalKind = 4; modalR = id; Render(); });
        }
        if (S.patrons.Count == 0) L(stage, 120, 80, 600, 100, "남은 상권이 없습니다.", 24, MUTE);

        // 장터: 위에서부터 객주, 점포, 난전
        for (int r = 2; r >= 0; r--)
        {
            int rr = r;
            float y = 190 + (2 - r) * 238;
            bool deckOn = on && S.decks[r].Count > 0;
            bool deckLeft = S.decks[r].Count > 0;
            var dk = Box(stage, 20, y, 92, 230, A(INK, deckLeft ? 1f : 0.3f), sSmall);
            Box(dk, 3, 3, 86, 224, deckLeft ? (Color)PANEL : A(PANEL, 0.6f));
            Box(dk, 3, 3, 86, 10, A(GC[r == 0 ? 3 : (r == 1 ? 2 : 1)], deckLeft ? 1f : 0.3f));   // 단계 띠: 난전 흰색, 점포 황금, 객주 빨강
            if (deckLeft) for (int k = 0; k < 3; k++) Box(dk, 16, 184 + k * 11, 60, 5, LINE);     // 쌓인 패
            L(dk, 0, 56, 92, 60, Rules.TIERS[r], 34, INK, TextAnchor.MiddleCenter, true);
            L(dk, 0, 118, 92, 36, S.decks[r].Count + "장", 22, MUTE, TextAnchor.MiddleCenter);
            if (deckOn) Click(dk, () => { modalKind = 3; modalR = rr; Render(); });
            for (int c = 0; c < 4; c++)
            {
                int cc = c;
                DrawCard(stage, 120 + c * 298, y, 290, 230, S.market[r][c], P, () => { modalKind = 1; modalR = rr; modalC = cc; Render(); });
            }
        }

        // 창고
        for (int gI = 0; gI < 6; gI++)
        {
            int g = gI;
            int cnt = sel.FindAll(v => v == g).Count;
            bool can = g < 5 && on && S.bank[g] > 0;
            Action pick = null;
            if (g == 5) pick = () => Toast("엽전은 가져올 수 없어요. 패를 외상으로 찜할 때 1개 받습니다. 엽전은 패를 살 때 모자란 물건 대신 낼 수 있어요.", true);
            else if (can) pick = () => ToggleStock(g);
            Disc(stage, 24 + g * 150, 912, 108, g, S.bank[g] + " " + GNAME[g], cnt, S.bank[g] == 0, pick);
        }
        Btn(stage, 940, 930, 180, 76, "가져오기", ACCENT, WHITE, 30, on && sel.Count > 0, () => { var pick = new List<int>(sel); Act(s => Rules.Take(s, pick)); });
        Btn(stage, 1130, 930, 180, 76, "차례 넘기기", PANEL, INK, 26, on, () => Act(Rules.Pass));
        L(stage, 940, 1012, 380, 56, "서로 다른 3개 또는 같은 것 2개\n같은 것은 한 번 더 누르면 2개", 19, MUTE, TextAnchor.UpperLeft);

        // 상단들
        for (int i = 0; i < S.players.Count; i++) DrawPlayer(1330, 80 + i * 136, S.players[i], i == S.turn && S.phase == "play", i == me && !local);

        // 외상 장부
        L(stage, 1330, 624, 310, 40, local && P != null ? P.name + " 외상 장부" : "내 외상 장부", 30, INK, TextAnchor.MiddleLeft, true);
        if (P != null)
        {
            // 손잡은 상권의 능력을 언제든 다시 볼 수 있는 버튼
            int mine2 = me;
            bool any = P.pat.Count > 0;
            Btn(stage, 1650, 624, 250, 40, "내 능력 보기 (" + P.pat.Count + ")", any ? (Color)GOLD : (Color)PANEL, INK, 20, true,
                () => { modalKind = 5; modalR = mine2; Render(); });
        }
        if (P != null)
        {
            int slots = Rules.ReserveLimit(P);
            float sw = (570f - (slots - 1) * 9f) / slots;
            for (int i = 0; i < slots; i++)
            {
                int ii = i;
                float sx = 1330 + i * (sw + 9f);
                if (i < P.res.Count) DrawCard(stage, sx, 668, sw, 150, P.res[i], P, () => { modalKind = 2; modalR = ii; Render(); });
                else
                {
                    Box(stage, sx, 668, sw, 150, A(LINE, 0.9f), sSmall);
                    Box(stage, sx + 3, 671, sw - 6, 144, A(PANEL, 0.75f));
                    L(stage, sx, 668, sw, 150, "빈 칸", 20, A(MUTE, 0.6f), TextAnchor.MiddleCenter);
                }
            }
        }

        // 기록
        var lg = Panel(stage, 1330, 830, 570, 240);
        var lt = L(lg, 16, 10, 540, 220, string.Join("\n", S.log.ToArray()), 20, MUTE, TextAnchor.UpperLeft);
        lt.lineSpacing = 1.1f;
        lt.verticalOverflow = VerticalWrapMode.Truncate;   // 오래된 기록은 아래에서 잘림
    }

    void DrawPlayer(float x, float y, PlayerState p, bool now, bool isMe)
    {
        var frame = Box(stage, x, y, 570, 128, now ? (Color)INK : (Color)LINE, sRound);
        int who = S.players.IndexOf(p);
        Click(frame, () => { modalKind = 5; modalR = who; Render(); });
        var pp = Box(stage, x + (now ? 4 : 2), y + (now ? 4 : 2), 570 - (now ? 8 : 4), 128 - (now ? 8 : 4), now ? (Color)WHITE : (Color)PANEL, sRound);
        L(pp, 14, 4, 280, 44, p.name + (isMe ? " (나)" : ""), 26, INK);
        L(pp, 262, 8, 80, 40, "외상 " + p.res.Count, 20, MUTE);
        var pill = Box(pp, 340, 10, 92, 36, p.pat.Count > 0 ? (Color)GOLD : A(LINE, 0.7f), sSmall);
        L(pill, 0, 0, 92, 36, "상권 " + p.pat.Count, 20, INK, TextAnchor.MiddleCenter);
        Fame(pp, 440, 8, 42);
        L(pp, 484, 0, 70, 56, p.pts.ToString(), 50, INK, TextAnchor.MiddleRight, true);
        for (int g = 0; g < 5; g++)
        {
            float x0 = 16 + g * 92;
            Chip(pp, x0, 62, 36, 44, g, p.bon[g].ToString(), false, p.bon[g] == 0, 24);
            Chip(pp, x0 + 44, 68, 34, 34, g, p.tok[g].ToString(), true, p.tok[g] == 0, 20);
        }
        Chip(pp, 496, 68, 34, 34, 5, p.tok[5].ToString(), true, p.tok[5] == 0, 20);
    }

    // 물건 토큰: 색 테두리 원 안에 그림, 아래에 글자. cnt 는 고른 개수
    void Disc(Transform parent, float x, float y, float size, int g, string label, int cnt, bool faded, Action onClick)
    {
        float al = faded ? 0.35f : 1f;
        if (cnt > 0) Box(parent, x - 8, y - 8, size + 16, size + 16, ACCENT, sCircle);
        var ring = Box(parent, x, y, size, size, A(g == 3 ? new Color32(150, 158, 156, 255) : GC[g], al), sCircle);
        Box(ring, 5, 5, size - 10, size - 10, WHITE, sCircle);
        var t = Tex("good-" + KEY[g]);
        float ic = size * 0.68f;
        if (t != null)
        {
            Art(ring, (size - ic) / 2f, (size - ic) / 2f, ic, ic, t, 1f);
            ring.GetChild(ring.childCount - 1).GetComponent<RawImage>().color = new Color(1, 1, 1, al);
        }
        else L(ring, 0, 0, size, size, GNAME[g].Substring(0, 1), (int)(size * 0.4f), INK, TextAnchor.MiddleCenter, true);
        if (label != null) L(parent, x - 20, y + size + 2, size + 40, 40, label, 26, A(INK, al), TextAnchor.MiddleCenter);
        if (cnt > 0)
        {
            var bd = Box(parent, x + size - 30, y - 10, 40, 40, ACCENT, sCircle);
            L(bd, 0, 0, 40, 40, cnt.ToString(), 24, WHITE, TextAnchor.MiddleCenter);
        }
        if (onClick != null) Click(ring, onClick);
    }

    // 패 한 장. id 가 -1 이면 빈 자리
    void DrawCard(Transform parent, float x, float y, float w, float h, int id, PlayerState p, Action onClick)
    {
        if (id < 0)
        {
            Box(parent, x, y, w, h, A(LINE, 0.9f), sSmall);
            Box(parent, x + 3, y + 3, w - 6, h - 6, A(PANEL, 0.75f));
            return;
        }
        var c = Rules.CARDS[id];
        bool can = p != null && Rules.CanPay(S, p, c);
        float bd = can ? 5f : 3f;
        var outer = Box(parent, x, y, w, h, can ? (Color)GOLD : (Color)INK, sSmall);
        float band = Mathf.Max(30f, Mathf.Round(h * 0.18f));
        Box(outer, bd, bd, w - bd * 2, h - bd * 2, WHITE);
        var bandRt = Box(outer, bd, bd, w - bd * 2, band, GC[c.g]);
        int fs = Mathf.RoundToInt(band * 0.78f);
        if (c.p > 0)
        {
            float fi = Mathf.Round(band * 0.86f);
            bool flag = Fame(bandRt, 4, (band - fi) / 2f, fi);
            L(bandRt, flag ? fi + 8 : 10, 0, 80, band, c.p.ToString(), fs, OnGood(c.g), TextAnchor.MiddleLeft, true);
        }
        L(bandRt, 60, 0, w - bd * 2 - 70, band, Rules.GOODS[c.g] + " " + Rules.TIERS[c.t], Mathf.RoundToInt(band * 0.5f), OnGood(c.g), TextAnchor.MiddleRight);

        float ay = bd + band, ah = h - bd * 2 - band, aw = w - bd * 2;
        var art = Tex("card-" + (c.t + 1) + "-" + KEY[c.g]);
        if (art != null) Art(outer, bd, ay, aw, ah, art, 1.5f);
        else
        {
            var ic = Tex("good-" + KEY[c.g]);
            float s = ah * 0.62f;
            if (ic != null) Art(outer, bd + aw - s - 10, ay + 8, s, s, ic, 1f);
        }

        if (S != null && c.g == S.fair)
        {
            // 장날 물건의 패: 오른쪽 위에 표시
            float tw = Mathf.Clamp(w * 0.3f, 54f, 110f), th = tw * 0.42f;
            var tag = Box(outer, w - bd - tw - 6, ay + 6, tw, th, GOLD, sSmall);
            L(tag, 0, 0, tw, th, "장날 -1", Mathf.RoundToInt(th * 0.56f), INK, TextAnchor.MiddleCenter);
        }

        float ps = Mathf.Clamp(h * 0.14f, 22f, 34f);
        float px = bd + 10;
        for (int g = 0; g < 5; g++)
        {
            if (c.cost[g] == 0) continue;
            Chip(outer, px, h - bd - ps - 10, ps, ps, g, c.cost[g].ToString(), true, p != null && p.bon[g] >= c.cost[g], Mathf.RoundToInt(ps * 0.64f));
            px += ps + 8;
        }
        if (onClick != null) Click(outer, onClick);
    }

    // ───────── 게임 설명서 창 ─────────
    // 제목과 본문 한 덩어리를 그리고, 다음 덩어리가 시작할 y 를 돌려줍니다. num 이 1 이상이면 번호 동그라미를 붙입니다.
    float HelpBlock(Transform p, float x, float y, float w, int num, string title, string body)
    {
        float tx = x;
        if (num > 0)
        {
            var c = Box(p, x, y + 1, 42, 42, ACCENT, sCircle);
            L(c, 0, 0, 42, 42, num.ToString(), 24, WHITE, TextAnchor.MiddleCenter);
            tx = x + 56;
        }
        L(p, tx, y, w - (tx - x), 44, title, num > 0 ? 30 : 34, INK, TextAnchor.MiddleLeft, true);
        var t = L(p, tx, y + 50, w - (tx - x), 10, body, 21, MUTE, TextAnchor.UpperLeft, false, true);
        t.lineSpacing = 1.3f;
        return y + 50 + t.preferredHeight + 22;
    }

    void HelpSheet()
    {
        var sh = Sheet(1640, 1010, true);
        L(sh, 56, 26, 800, 80, "게임 설명서", 58, INK, TextAnchor.MiddleLeft, true);
        Btn(sh, 1404, 34, 180, 66, "닫기", ACCENT, WHITE, 28, true, () => { helpOpen = false; Render(); });
        Box(sh, 56, 114, 1528, 3, LINE);

        float y = 134;
        y = HelpBlock(sh, 56, y, 730, 0, "목표",
            "물건을 모아 패를 구입하고 명성을 쌓습니다. 누군가 목표 명성에 닿으면 그 바퀴를 끝까지 돕니다. 명성이 가장 높은 상단이 이기고, 같으면 패를 적게 연 상단이 이깁니다.");
        y = HelpBlock(sh, 56, y, 730, 0, "내 차례에 하는 일", "아래 셋 중 하나를 고릅니다.");
        y = HelpBlock(sh, 56, y, 730, 1, "물건 떼기",
            "서로 다른 물건을 3개까지 가져옵니다. 또는 창고에 4개 이상 남은 물건을 2개 가져옵니다. 같은 물건을 한 번 더 누르면 2개가 됩니다.");
        y = HelpBlock(sh, 56, y, 730, 2, "패 구입하기",
            "패에 적힌 값만큼 물건을 내고 패를 구입합니다. 깃발 옆 숫자가 그 패의 명성입니다. 구입한 패는 그 물건 값을 1개씩 계속 깎아 줍니다.");
        HelpBlock(sh, 56, y, 730, 3, "외상",
            "패 1장을 찜하고 엽전 1개를 받습니다. 찜한 패는 나만 구입할 수 있습니다. 3장까지 찜할 수 있습니다.");

        Box(sh, 818, 134, 3, 840, LINE);
        float y2 = 134;
        y2 = HelpBlock(sh, 852, y2, 730, 0, "엽전",
            "어떤 물건 대신으로도 쓸 수 있습니다. 외상을 할 때만 얻습니다.");
        y2 = HelpBlock(sh, 852, y2, 730, 0, "물건 한도",
            "손에 든 물건과 엽전은 합쳐서 10개까지입니다. 넘으면 차례가 끝날 때 골라서 창고에 돌려놓습니다.");
        y2 = HelpBlock(sh, 852, y2, 730, 0, "장날",
            "한 바퀴가 돌 때마다 장날 물건이 바뀝니다. 장날 물건의 패는 값이 1개 쌉니다. 화면 위쪽과 패의 노란 딱지로 알 수 있습니다.");
        y2 = HelpBlock(sh, 852, y2, 730, 0, "상권",
            "상권 패에 적힌 수만큼 패를 구입하면 그 차례가 끝날 때 손잡습니다. 명성 " + Rules.PATRON_FAME + "와 능력을 얻습니다. 상권 패를 누르면 능력을 볼 수 있습니다.");
        HelpBlock(sh, 852, y2, 730, 0, "알아 두면 좋은 것",
            "패나 더미를 누르면 구입하기와 외상을 고를 수 있습니다. 상단 이름표나 내 능력 보기를 누르면 손잡은 상권의 능력이 보입니다. 테두리가 노란 패는 지금 구입할 수 있는 패입니다.");
    }

    // ───────── 창 ─────────
    RectTransform Sheet(float w, float h, bool closable)
    {
        var veil = Box(stage, 0, 0, 1920, 1080, A(INK, 0.55f));
        veil.GetComponent<Image>().raycastTarget = true;
        if (closable) Click(veil, () => { modalKind = 0; helpOpen = false; Render(); });
        float x = (1920 - w) / 2f, y = (1080 - h) / 2f;
        var edge = Box(stage, x - 3, y - 3, w + 6, h + 6, INK, sRound);
        edge.GetComponent<Image>().raycastTarget = true;   // 창 안을 눌러도 닫히지 않게
        return Box(stage, x, y, w, h, PANEL, sRound);
    }

    void Modals()
    {
        int me = MeIdx();
        PlayerState P = me >= 0 ? S.players[me] : null;
        bool mine = MyTurn(), on = mine && !S.pend;

        if (S.phase == "end")
        {
            var rk = Rules.Ranking(S);
            var winPic = Tex("win");
            float top = winPic != null ? 430f : 0f;   // 그림을 자르지 않고 원래 비율(8:5)로
            var sh = Sheet(760, top + 220 + rk.Count * 70 + 120, false);
            if (winPic != null)
            {
                Box(sh, 57, 27, 646, 406, INK, sSmall);
                Art(sh, 60, 30, 640, 400, winPic, 1.6f);
            }
            L(sh, 40, top + 30, 680, 90, rk[0].name + "의 승리!", 64, INK, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < rk.Count; i++)
            {
                float y = top + 150 + i * 70;
                L(sh, 40, y, 90, 60, (i + 1) + "등", 30, MUTE);
                L(sh, 130, y, 340, 60, rk[i].name, 32, INK);
                L(sh, 440, y, 140, 60, "패 " + rk[i].n + "장", 24, MUTE);
                Fame(sh, 590, y + 8, 44);
                L(sh, 640, y, 80, 60, rk[i].pts.ToString(), 50, INK, TextAnchor.MiddleRight, true);
            }
            float by = top + 170 + rk.Count * 70;
            if (local || S.host == myId) Btn(sh, 40, by, 300, 84, "한 판 더", ACCENT, WHITE, 32, true, Again);
            else L(sh, 40, by, 400, 84, "방장이 새 판을 열 수 있어요.", 24, MUTE);
            Btn(sh, 480, by, 240, 84, "나가기", WHITE, INK, 30, true, Leave);
            return;
        }

        if (mine && S.pend && P != null)
        {
            var sh = Sheet(1040, 420, false);
            int limit = Rules.HandLimit(P);
            int over = P.TokenCount() - limit;
            L(sh, 40, 24, 960, 70, "물건이 " + limit + "개를 넘었어요", 48, INK, TextAnchor.MiddleLeft, true);
            L(sh, 40, 96, 960, 44, "돌려놓을 물건을 눌러 " + over + "개를 창고에 돌려놓으세요.", 28, MUTE, TextAnchor.MiddleLeft, false, true);
            for (int gI = 0; gI < 6; gI++)
            {
                int g = gI;
                Disc(sh, 60 + g * 160, 180, 120, g, P.tok[g] + " " + GNAME[g], 0, P.tok[g] == 0, P.tok[g] > 0 ? (Action)(() => Act(s => Rules.Return(s, g))) : null);
            }
            return;
        }

        if (modalKind == 0) return;

        if (modalKind == 3)
        {
            var sh = Sheet(760, 330, true);
            L(sh, 40, 24, 680, 70, Rules.TIERS[modalR] + " 더미", 48, INK, TextAnchor.MiddleLeft, true);
            L(sh, 40, 100, 680, 80, "맨 위 패를 보지 않고 외상으로 찜합니다. 엽전 1개를 받아요.", 26, INK, TextAnchor.UpperLeft, false, true);
            int r = modalR;
            Btn(sh, 40, 210, 340, 84, "외상으로 찜하기", ACCENT, WHITE, 30, on && P != null && P.res.Count < Rules.ReserveLimit(P), () => Act(s => Rules.Reserve(s, r, 0, 0)));
            Btn(sh, 480, 210, 240, 84, "닫기", WHITE, INK, 30, true, () => { modalKind = 0; Render(); });
            return;
        }

        if (modalKind == 5)
        {
            if (modalR < 0 || modalR >= S.players.Count) { modalKind = 0; return; }
            var who = S.players[modalR];
            int rowsN = Mathf.Max(1, who.pat.Count);
            var sh = Sheet(900, 250 + rowsN * 76 + 110, true);
            L(sh, 40, 24, 560, 70, who.name, 48, INK, TextAnchor.MiddleLeft, true);
            Fame(sh, 720, 34, 50);
            L(sh, 776, 24, 84, 70, who.pts.ToString(), 54, INK, TextAnchor.MiddleRight, true);
            L(sh, 40, 100, 820, 40, "구입한 패 " + who.n + "장 · 외상 " + who.res.Count + "장 · 물건 " + who.TokenCount() + "/" + Rules.HandLimit(who), 24, MUTE);
            L(sh, 40, 160, 820, 50, "손잡은 상권과 능력", 32, INK, TextAnchor.MiddleLeft, true);
            if (who.pat.Count == 0) L(sh, 40, 220, 820, 60, "아직 손잡은 상권이 없습니다.", 24, MUTE);
            for (int i = 0; i < who.pat.Count; i++)
            {
                int pt = who.pat[i];
                var row = Box(sh, 40, 220 + i * 76, 820, 66, GOLD, sSmall);
                var thumb = Tex("patron-" + PKEY[pt]);
                float nx = 16;
                if (thumb != null) { Art(row, 4, 4, 116, 58, thumb, 2f); nx = 132; }
                L(row, nx, 0, 200, 66, Rules.PATRONS[pt], 28, INK, TextAnchor.MiddleLeft, true);
                L(row, nx + 196, 0, 820 - nx - 206, 66, Rules.PATRON_PERK[pt], 21, INK, TextAnchor.MiddleLeft);
                Click(row, () => { modalKind = 4; modalR = pt; Render(); });   // 누르면 그 상권의 큰 그림
            }
            Btn(sh, 660, 250 + rowsN * 76, 200, 70, "닫기", WHITE, INK, 28, true, () => { modalKind = 0; Render(); });
            return;
        }

        if (modalKind == 4)
        {
            int pid = modalR;
            var sh = Sheet(900, 760, true);
            var pic = Tex("patron-" + PKEY[pid]);
            Box(sh, 37, 33, 826, 416, INK, sSmall);
            if (pic != null) Art(sh, 40, 36, 820, 410, pic, 2f);
            else Box(sh, 40, 36, 820, 410, WHITE);
            L(sh, 40, 458, 600, 70, Rules.PATRONS[pid], 54, INK, TextAnchor.MiddleLeft, true);
            L(sh, 640, 458, 220, 70, "명성 +" + Rules.PATRON_FAME, 40, INK, TextAnchor.MiddleRight, true);
            var need = Rules.PATRON_REQ[pid];
            float cx = 40;
            for (int g = 0; g < 5; g++)
            {
                if (need[g] == 0) continue;
                bool done = P != null && P.bon[g] >= need[g];
                Chip(sh, cx, 540, 44, 44, g, need[g].ToString(), false, false, 28);
                string have = P != null ? " (내 패 " + P.bon[g] + ")" : "";
                L(sh, cx + 54, 536, 220, 52, Rules.GOODS[g] + have, 24, done ? (Color)ACCENT : (Color)MUTE);
                cx += 270;
            }
            var perk = Box(sh, 40, 596, 820, 54, GOLD, sSmall);
            L(perk, 16, 0, 790, 54, "능력: " + Rules.PATRON_PERK[pid], 26, INK, TextAnchor.MiddleLeft);
            L(sh, 40, 660, 600, 84, "이 물건의 패를 적힌 수만큼 구입하면, 그 차례가 끝날 때 저절로 손잡습니다.", 22, MUTE, TextAnchor.UpperLeft);
            Btn(sh, 660, 668, 200, 70, "닫기", WHITE, INK, 28, true, () => { modalKind = 0; Render(); });
            return;
        }

        int id = -1;
        if (modalKind == 2) { if (P != null && modalR < P.res.Count) id = P.res[modalR]; }
        else id = S.market[modalR][modalC];
        if (id < 0) { modalKind = 0; return; }
        var card = Rules.CARDS[id];
        var sheet = Sheet(820, 700, true);
        DrawCard(sheet, 160, 36, 500, 400, id, P, null);
        int[] pay = null; int coin = 0;
        bool canPay = P != null && Rules.PayFor(S, P, card, out pay, out coin);
        string msg;
        if (canPay)
        {
            var parts = new List<string>();
            for (int g = 0; g < 5; g++) if (pay[g] > 0) parts.Add(Rules.GOODS[g] + " " + pay[g]);
            if (coin > 0) parts.Add("엽전 " + coin);
            msg = parts.Count > 0 ? "낼 것: " + string.Join(", ", parts.ToArray()) : "낼 것 없음. 점포 할인으로 공짜예요!";
        }
        else msg = "아직 물건이 모자라요. 흐린 숫자는 내 점포가 이미 깎아 준 값입니다.";
        L(sheet, 40, 452, 740, 80, msg, 26, MUTE, TextAnchor.MiddleCenter, false, true);
        int mk = modalKind, mr = modalR, mc = modalC;
        Btn(sheet, 40, 560, 240, 96, "패 구입하기", ACCENT, WHITE, 34, on && canPay, () => Act(s => mk == 2 ? Rules.Buy(s, mr, 0, 0) : Rules.Buy(s, -1, mr, mc)));
        if (mk == 1) Btn(sheet, 300, 560, 290, 96, "외상으로 찜하기", WHITE, INK, 28, on && P != null && P.res.Count < Rules.ReserveLimit(P), () => Act(s => Rules.Reserve(s, -1, mr, mc)));
        Btn(sheet, 610, 560, 170, 96, "닫기", WHITE, INK, 30, true, () => { modalKind = 0; Render(); });
    }
}
