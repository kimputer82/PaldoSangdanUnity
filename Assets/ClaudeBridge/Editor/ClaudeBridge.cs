using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using UnityEngine.UI;

// Claude가 파일로 에디터를 다루기 위한 다리입니다. 에디터에서만 동작하고 빌드에는 들어가지 않습니다.
// 프로젝트 폴더의 ClaudeBridge/cmd.txt 에 "<번호> <명령> <인자>" 한 줄을 쓰면 실행하고 result.txt 에 답을 씁니다.
// 명령: ping, refresh, play, stop, shot, ui, press <글자>, pressi <번호>, type <글자>, state, endgame, givepatron <번호>, webcheck, build
// 게임 스크립트와 따로 컴파일되므로, 게임 코드에 오류가 있어도 이 다리는 살아서 오류를 compile.txt 에 적습니다.
[InitializeOnLoad]
public static class ClaudeBridge
{
    static readonly string Dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "ClaudeBridge");
    static readonly object gate = new object();
    static double nextPoll, nextBeat, zombieCheckAt = -1;
    static string pendingBuild;   // 빌드할 폴더. 답을 먼저 쓴 뒤 다음 틱에서 빌드를 시작합니다

    static ClaudeBridge()
    {
        Directory.CreateDirectory(Dir);
        try
        {
            var lp = Path.Combine(Dir, "log.txt");
            if (File.Exists(lp) && new FileInfo(lp).Length > 300000) File.Delete(lp);
        }
        catch (Exception) { }
        Append("log.txt", "--- bridge loaded " + DateTime.Now.ToString("HH:mm:ss") + "\n");
        Append("compile.txt", "loaded " + DateTime.Now.ToString("HH:mm:ss") + "\n");
        Application.logMessageReceivedThreaded += OnLog;
        CompilationPipeline.compilationStarted += OnCompileStart;
        CompilationPipeline.assemblyCompilationFinished += OnAssembly;
        CompilationPipeline.compilationFinished += OnCompileEnd;
        EditorApplication.update += Tick;
        zombieCheckAt = EditorApplication.timeSinceStartup + 2.0;
    }

    static void Write(string name, string text)
    {
        try { File.WriteAllText(Path.Combine(Dir, name), text, new UTF8Encoding(false)); }
        catch (Exception) { }
    }

    static void Append(string name, string text)
    {
        lock (gate)
        {
            try { File.AppendAllText(Path.Combine(Dir, name), text, new UTF8Encoding(false)); }
            catch (Exception) { }
        }
    }

    static void OnLog(string condition, string stack, LogType type)
    {
        string line = "[" + type + "] " + condition + "\n";
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
        {
            var lines = (stack ?? "").Split('\n');
            for (int i = 0; i < lines.Length && i < 6; i++)
                if (lines[i].Trim().Length > 0) line += "    " + lines[i].Trim() + "\n";
        }
        Append("log.txt", line);
    }

    static void OnCompileStart(object ctx)
    {
        Write("compile.txt", "compiling " + DateTime.Now.ToString("HH:mm:ss") + "\n");
    }

    static void OnAssembly(string assemblyPath, CompilerMessage[] messages)
    {
        var sb = new StringBuilder();
        int errors = 0;
        foreach (var m in messages)
        {
            if (m.type != CompilerMessageType.Error) continue;
            errors++;
            sb.Append("ERROR ").Append(m.file).Append(':').Append(m.line).Append(' ').Append(m.message).Append('\n');
        }
        Append("compile.txt", Path.GetFileName(assemblyPath) + " errors=" + errors + "\n" + sb);
    }

    static void OnCompileEnd(object ctx)
    {
        Append("compile.txt", "finished " + DateTime.Now.ToString("HH:mm:ss") + "\n");
    }

    static void Tick()
    {
        double now = EditorApplication.timeSinceStartup;
        if (now >= nextBeat)
        {
            nextBeat = now + 1.0;
            Write("status.txt", DateTime.Now.ToString("HH:mm:ss") + " playing=" + EditorApplication.isPlaying +
                " compiling=" + EditorApplication.isCompiling + " updating=" + EditorApplication.isUpdating + "\n");
        }
        if (zombieCheckAt > 0 && now >= zombieCheckAt)
        {
            zombieCheckAt = -1;
            StopIfStale();
        }
        if (pendingBuild != null)
        {
            string dir = pendingBuild;
            pendingBuild = null;
            DoBuild(dir);
            return;
        }
        if (now < nextPoll) return;
        nextPoll = now + 0.3;
        string cmdPath = Path.Combine(Dir, "cmd.txt");
        if (!File.Exists(cmdPath)) return;
        string text;
        try
        {
            text = File.ReadAllText(cmdPath).Trim();
            File.Delete(cmdPath);
        }
        catch (Exception) { return; }
        if (text.Length == 0) return;
        string line = text.Split('\n')[0].Trim();
        string[] parts = line.Split(new[] { ' ' }, 3);
        string id = parts[0];
        string verb = parts.Length > 1 ? parts[1] : "";
        string arg = parts.Length > 2 ? parts[2] : "";
        try { Write("result.txt", id + " ok\n" + Run(verb, arg) + "\n"); }
        catch (Exception e) { Write("result.txt", id + " err\n" + e.Message + "\n"); }
    }

    static string Run(string verb, string arg)
    {
        switch (verb)
        {
            case "ping":
                return "pong playing=" + EditorApplication.isPlaying + " compiling=" + EditorApplication.isCompiling;
            case "refresh":
                if (EditorApplication.isPlaying) throw new Exception("플레이 중에는 새로 고치지 않음. 먼저 stop");
                AssetDatabase.Refresh();
                return "refreshed";
            case "play":
                if (EditorApplication.isCompiling) throw new Exception("아직 컴파일 중");
                EditorApplication.isPlaying = true;
                return "entering play mode";
            case "stop":
                EditorApplication.isPlaying = false;
                return "leaving play mode";
            case "shot":
            {
                Root();
                string p = Path.Combine(Dir, "shot.png");
                if (File.Exists(p)) File.Delete(p);
                ScreenCapture.CaptureScreenshot(p);
                return "capturing";
            }
            case "ui":
                return DumpUi();
            case "press":
            {
                var list = Buttons();
                Button hit = null;
                foreach (var b in list) if (b.interactable && Label(b) == arg) hit = b;
                if (hit == null) foreach (var b in list) if (b.interactable && Label(b).Contains(arg)) hit = b;
                if (hit == null) throw new Exception("그런 버튼이 없음: " + arg);
                hit.onClick.Invoke();
                return "pressed " + Label(hit);
            }
            case "pressi":
            {
                var list = Buttons();
                int i = int.Parse(arg);
                if (i < 0 || i >= list.Length) throw new Exception("번호가 범위를 벗어남: " + i + " / " + list.Length);
                if (!list[i].interactable) throw new Exception("꺼진 버튼: " + Label(list[i]));
                list[i].onClick.Invoke();
                return "pressed B" + i + " " + Label(list[i]);
            }
            case "type":
            {
                var f = Root().GetComponentInChildren<InputField>(false);
                if (f == null) throw new Exception("입력 칸이 없음");
                f.text = arg;
                return "typed " + f.text;
            }
            case "webcheck":
                return "webSupported=" + BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL) +
                       " active=" + EditorUserBuildSettings.activeBuildTarget;
            case "build":   // 웹(WebGL) 빌드를 프로젝트의 Build/Web 폴더에 만듦. 진행과 결과는 build.txt
            {
                if (EditorApplication.isPlaying) throw new Exception("플레이 중에는 빌드하지 않음. 먼저 stop");
                if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
                    throw new Exception("Web Build Support 모듈이 설치되어 있지 않음");
                string outDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Build", "Web");
                Write("build.txt", "building " + DateTime.Now.ToString("HH:mm:ss") + " -> " + outDir + "\n");
                pendingBuild = outDir;
                return "build started";
            }
            case "givepatron":   // 시험용: 지금 차례인 상단에게 상권(0~6)을 줌
            {
                var comp = Root().GetComponent("PaldoGame");
                var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                object s = comp.GetType().GetField("S", flags).GetValue(comp);
                if (s == null) throw new Exception("진행 중인 판이 없음");
                var players = (System.Collections.IList)s.GetType().GetField("players").GetValue(s);
                int turn = (int)s.GetType().GetField("turn").GetValue(s);
                object pl = players[turn];
                var pat = (System.Collections.IList)pl.GetType().GetField("pat").GetValue(pl);
                pat.Add(int.Parse(arg));
                comp.GetType().GetMethod("Render", flags).Invoke(comp, null);
                return "given " + arg;
            }
            case "endgame":   // 시험용: 지금 판을 끝난 것으로 바꿔 승리 창을 띄움
            {
                var comp = Root().GetComponent("PaldoGame");
                var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                object s = comp.GetType().GetField("S", flags).GetValue(comp);
                if (s == null) throw new Exception("진행 중인 판이 없음");
                s.GetType().GetField("phase").SetValue(s, "end");
                comp.GetType().GetMethod("Render", flags).Invoke(comp, null);
                return "ended";
            }
            case "state":
            {
                var comp = Root().GetComponent("PaldoGame");
                var fS = comp.GetType().GetField("S", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                object s = fS.GetValue(comp);
                if (s == null) return "null";
                return (string)s.GetType().GetMethod("ToJson").Invoke(s, null);
            }
        }
        throw new Exception("모르는 명령: " + verb);
    }

    // 플레이 중에 코드가 다시 컴파일되면 게임 오브젝트는 남지만 내부 상태가 비어 버튼이 먹통이 됩니다. 그때는 플레이를 멈춥니다.
    static void StopIfStale()
    {
        if (!EditorApplication.isPlaying) return;
        var go = GameObject.Find("PaldoGame");
        if (go == null) return;
        var comp = go.GetComponent("PaldoGame");
        if (comp == null) return;
        var f = comp.GetType().GetField("stage", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (f == null) return;
        var v = f.GetValue(comp) as UnityEngine.Object;
        if (v == null)
        {
            Debug.LogWarning("팔도상단: 플레이 중에 코드가 바뀌어 플레이를 멈췄습니다. 다시 Play를 눌러 주세요.");
            EditorApplication.isPlaying = false;
        }
    }

    static void DoBuild(string outDir)
    {
        try
        {
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            Append("build.txt", "result=" + s.result + " errors=" + s.totalErrors + " bytes=" + s.totalSize +
                " seconds=" + (int)s.totalTime.TotalSeconds + " done " + DateTime.Now.ToString("HH:mm:ss") + "\n");
        }
        catch (Exception e)
        {
            Append("build.txt", "exception " + e.Message + "\n");
        }
    }

    static GameObject Root()
    {
        if (!EditorApplication.isPlaying) throw new Exception("플레이 모드가 아님");
        var go = GameObject.Find("PaldoGame");
        if (go == null) throw new Exception("PaldoGame 오브젝트가 없음");
        return go;
    }

    static Button[] Buttons() { return Root().GetComponentsInChildren<Button>(false); }

    static string Label(Component c)
    {
        var parts = new List<string>();
        foreach (var t in c.GetComponentsInChildren<Text>(false))
        {
            string s = (t.text ?? "").Replace("\n", " ").Trim();
            if (s.Length > 0) parts.Add(s);
        }
        return string.Join("|", parts.ToArray());
    }

    static string DumpUi()
    {
        var sb = new StringBuilder();
        var root = Root();
        var list = root.GetComponentsInChildren<Button>(false);
        for (int i = 0; i < list.Length; i++)
            sb.Append('B').Append(i).Append(list[i].interactable ? " " : " (off) ").Append(Label(list[i])).Append('\n');
        foreach (var f in root.GetComponentsInChildren<InputField>(false))
            sb.Append("I ").Append(f.text).Append('\n');
        foreach (var t in root.GetComponentsInChildren<Text>(false))
        {
            if (t.GetComponentInParent<Button>() != null || t.GetComponentInParent<InputField>() != null) continue;
            string s = (t.text ?? "").Replace("\n", " / ").Trim();
            if (s.Length > 0) sb.Append("T ").Append(s.Length > 90 ? s.Substring(0, 90) + "..." : s).Append('\n');
        }
        return sb.ToString();
    }
}
