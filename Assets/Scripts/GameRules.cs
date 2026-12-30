using System;
using System.Collections.Generic;

// 팔도상단의 규칙. 화면과 상관없는 순수 계산만 담습니다. 웹 버전(src/game.html)의 규칙과 같습니다.

public class Card
{
    public int id, t, g, p;      // 번호, 단계(0 난전·1 점포·2 객주), 물건, 명성
    public int[] cost;           // 물건 다섯 가지의 값
}

public class PlayerState
{
    public string id = "", name = "";
    public int[] tok = new int[6];   // 손에 든 물건 5종 + 엽전
    public int[] bon = new int[5];   // 연 패가 깎아 주는 값
    public int pts, n;               // 명성, 연 패 수
    public List<int> res = new List<int>();   // 외상으로 찜한 패
    public List<int> pat = new List<int>();   // 손잡은 상권

    public int TokenCount()
    {
        int s = 0;
        for (int i = 0; i < 6; i++) s += tok[i];
        return s;
    }
}

public class GameState
{
    public string phase = "lobby", host = "";
    public int goal = 15, turn;
    public int fair = -1;        // 오늘의 장날 물건 (0~4). 그 물건의 패는 값이 1개 쌉니다. -1 이면 없음
    public bool final, pend;
    public List<PlayerState> players = new List<PlayerState>();
    public List<int>[] decks;
    public int[][] market;       // 빈 칸은 -1
    public int[] bank;
    public List<int> patrons = new List<int>();
    public List<string> log = new List<string>();

    public PlayerState Current { get { return players[turn]; } }

    public string ToJson()
    {
        var d = new Dictionary<string, object>();
        d["phase"] = phase;
        d["host"] = host;
        d["goal"] = goal;
        var pl = new List<object>();
        foreach (var p in players)
        {
            var o = new Dictionary<string, object>();
            o["id"] = p.id; o["name"] = p.name;
            o["tok"] = p.tok; o["bon"] = p.bon; o["pts"] = p.pts; o["n"] = p.n;
            o["res"] = p.res; o["pat"] = p.pat;
            pl.Add(o);
        }
        d["players"] = pl;
        if (phase != "lobby")
        {
            d["turn"] = turn; d["final"] = final; d["pend"] = pend; d["fair"] = fair;
            d["decks"] = decks;
            var mk = new List<object>();
            foreach (var row in market)
            {
                var r = new List<object>();
                foreach (int id in row) r.Add(id < 0 ? null : (object)id);
                mk.Add(r);
            }
            d["market"] = mk;
            d["bank"] = bank;
            d["patrons"] = patrons;
            d["log"] = log;
        }
        return MiniJson.Serialize(d);
    }

    static object Get(Dictionary<string, object> d, string k)
    {
        object v;
        return d.TryGetValue(k, out v) ? v : null;
    }
    static int I(object o) { return o == null ? 0 : Convert.ToInt32(o); }
    static bool B(object o) { return o != null && Convert.ToBoolean(o); }
    static string Str(object o) { return o == null ? "" : o.ToString(); }
    static List<int> IL(object o)
    {
        var l = new List<int>();
        var src = o as List<object>;
        if (src != null) foreach (var x in src) l.Add(x == null ? -1 : Convert.ToInt32(x));
        return l;
    }
    static int[] IA(object o, int len)
    {
        var a = new int[len];
        var l = IL(o);
        for (int i = 0; i < len && i < l.Count; i++) a[i] = l[i];
        return a;
    }

    public static GameState FromObj(object obj)
    {
        var d = obj as Dictionary<string, object>;
        var s = new GameState();
        if (d == null) return s;
        s.phase = Str(Get(d, "phase"));
        s.host = Str(Get(d, "host"));
        s.goal = I(Get(d, "goal"));
        s.turn = I(Get(d, "turn"));
        s.final = B(Get(d, "final"));
        s.pend = B(Get(d, "pend"));
        s.fair = Get(d, "fair") != null ? I(Get(d, "fair")) : -1;
        var pl = Get(d, "players") as List<object>;
        if (pl != null)
        {
            foreach (var po in pl)
            {
                var pd = po as Dictionary<string, object>;
                if (pd == null) continue;
                var p = new PlayerState();
                p.id = Str(Get(pd, "id")); p.name = Str(Get(pd, "name"));
                p.tok = IA(Get(pd, "tok"), 6); p.bon = IA(Get(pd, "bon"), 5);
                p.pts = I(Get(pd, "pts")); p.n = I(Get(pd, "n"));
                p.res = IL(Get(pd, "res")); p.pat = IL(Get(pd, "pat"));
                s.players.Add(p);
            }
        }
        s.decks = new List<int>[3];
        s.market = new int[3][];
        var dk = Get(d, "decks") as List<object>;
        var mk = Get(d, "market") as List<object>;
        for (int t = 0; t < 3; t++)
        {
            s.decks[t] = dk != null && t < dk.Count ? IL(dk[t]) : new List<int>();
            s.market[t] = new int[] { -1, -1, -1, -1 };
            if (mk != null && t < mk.Count)
            {
                var row = IL(mk[t]);
                for (int c = 0; c < 4 && c < row.Count; c++) s.market[t][c] = row[c];
            }
        }
        s.bank = IA(Get(d, "bank"), 6);
        s.patrons = IL(Get(d, "patrons"));
        var lg = Get(d, "log") as List<object>;
        if (lg != null) foreach (var x in lg) s.log.Add(Str(x));
        return s;
    }

    public GameState Clone() { return FromObj(MiniJson.Parse(ToJson())); }
}

public static class Rules
{
    public static readonly string[] GOODS = { "비단", "인삼", "유기", "소금", "먹" };
    public static readonly string[] TIERS = { "난전", "점포", "객주" };
    public static readonly string[] PATRONS = { "개성 송상", "의주 만상", "동래 내상", "평양 유상", "경강상인", "한양 시전", "팔도 보부상" };
    // 상권과 손잡는 조건: 물건별로 열어야 하는 패 수
    public static readonly int[][] PATRON_REQ =
    {
        new[] { 0, 3, 0, 0, 3 }, new[] { 3, 3, 0, 0, 0 }, new[] { 0, 0, 3, 3, 0 },
        new[] { 2, 0, 2, 0, 2 }, new[] { 2, 2, 0, 2, 0 }, new[] { 0, 0, 2, 2, 2 },
        new[] { 1, 1, 1, 1, 1 }
    };
    // 상권과 손잡으면 명성과 함께 얻는 능력 (PATRONS 와 같은 순서)
    public const int PATRON_FAME = 2;
    public static readonly string[] PATRON_PERK =
    {
        "인삼 패를 열 때 값 1개 할인",
        "비단 패를 열 때 값 1개 할인",
        "물건을 12개까지 들 수 있음",
        "외상을 4장까지 할 수 있음",
        "서로 다른 물건을 4개까지 뗄 수 있음",
        "객주 패를 열 때 값 1개 할인",
        "같은 물건 2개를 창고에 2개만 있어도 뗄 수 있음"
    };

    public static bool Has(PlayerState p, int patron) { return p != null && p.pat.Contains(patron); }
    public static int HandLimit(PlayerState p) { return Has(p, 2) ? 12 : 10; }       // 동래 내상
    public static int ReserveLimit(PlayerState p) { return Has(p, 3) ? 4 : 3; }      // 평양 유상
    public static int MaxKinds(PlayerState p) { return Has(p, 4) ? 4 : 3; }          // 경강상인
    public static int PairNeed(PlayerState p) { return Has(p, 6) ? 2 : 4; }          // 팔도 보부상

    // 이 패를 열 때 깎이는 개수: 장날 물건이면 1, 상권 능력마다 1
    public static int Discount(GameState s, PlayerState p, Card c)
    {
        int d = 0;
        if (s != null && c.g == s.fair) d++;
        if (Has(p, 0) && c.g == 1) d++;   // 개성 송상: 인삼
        if (Has(p, 1) && c.g == 0) d++;   // 의주 만상: 비단
        if (Has(p, 5) && c.t == 2) d++;   // 한양 시전: 객주
        return d;
    }

    // 패 구성: { 명성, (내 물건에서 몇 칸 옆 물건, 개수) ... } — 물건 다섯 가지에 똑같이 돌려 적용
    static readonly int[][][] PLAN =
    {
        new[] { new[] { 0, 1, 3 }, new[] { 0, 2, 2, 3, 1 }, new[] { 0, 1, 1, 4, 2 }, new[] { 0, 1, 1, 2, 1, 3, 1 },
                new[] { 0, 2, 2, 4, 2 }, new[] { 0, 1, 1, 2, 1, 3, 1, 4, 1 }, new[] { 1, 3, 4 } },
        new[] { new[] { 1, 1, 3, 2, 2 }, new[] { 1, 2, 3, 4, 3 }, new[] { 2, 3, 5 }, new[] { 2, 1, 4, 4, 2 },
                new[] { 2, 0, 2, 2, 3, 3, 2 }, new[] { 3, 4, 6 } },
        new[] { new[] { 3, 1, 3, 2, 3, 3, 3, 4, 2 }, new[] { 4, 2, 7 }, new[] { 4, 0, 3, 1, 5, 3, 3 }, new[] { 5, 4, 7, 0, 3 } }
    };

    public static readonly List<Card> CARDS = BuildCards();
    static readonly Random rng = new Random();

    static List<Card> BuildCards()
    {
        var list = new List<Card>();
        for (int t = 0; t < 3; t++)
            for (int g = 0; g < 5; g++)
                foreach (var tpl in PLAN[t])
                {
                    var c = new Card { id = list.Count, t = t, g = g, p = tpl[0], cost = new int[5] };
                    for (int k = 1; k + 1 < tpl.Length; k += 2) c.cost[(g + tpl[k]) % 5] = tpl[k + 1];
                    list.Add(c);
                }
        return list;
    }

    static void Shuffle<T>(List<T> a)
    {
        for (int i = a.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            T tmp = a[i]; a[i] = a[j]; a[j] = tmp;
        }
    }

    static int Pop(List<int> d)
    {
        if (d.Count == 0) return -1;
        int v = d[d.Count - 1];
        d.RemoveAt(d.Count - 1);
        return v;
    }

    public static GameState NewGame(List<PlayerState> people, int goal, string host)
    {
        int n = people.Count, per = n + 2;
        var s = new GameState { phase = "play", host = host, goal = goal };
        s.decks = new List<int>[3];
        s.market = new int[3][];
        for (int t = 0; t < 3; t++)
        {
            s.decks[t] = new List<int>();
            foreach (var c in CARDS) if (c.t == t) s.decks[t].Add(c.id);
            Shuffle(s.decks[t]);
            s.market[t] = new int[4];
            for (int c = 0; c < 4; c++) s.market[t][c] = Pop(s.decks[t]);
        }
        foreach (var p in people) s.players.Add(new PlayerState { id = p.id, name = p.name });
        Shuffle(s.players);
        s.bank = new[] { per, per, per, per, per, 5 };
        var pats = new List<int>();
        for (int i = 0; i < PATRONS.Length; i++) pats.Add(i);
        Shuffle(pats);
        s.patrons = pats.GetRange(0, n + 1);
        s.log.Add("장이 열렸습니다.");
        NewFair(s);
        return s;
    }

    static void Say(GameState s, string t)
    {
        s.log.Insert(0, t);
        if (s.log.Count > 8) s.log.RemoveRange(8, s.log.Count - 8);
    }

    // 이 패를 열 때 실제로 내야 하는 물건 수: 값에서 내 점포 수를 빼고, 할인은 가장 많이 남은 물건부터 1개씩 깎습니다
    public static int[] Needs(GameState s, PlayerState p, Card card)
    {
        var need = new int[5];
        for (int i = 0; i < 5; i++) need[i] = Math.Max(0, card.cost[i] - p.bon[i]);
        for (int k = Discount(s, p, card); k > 0; k--)
        {
            int big = 0;
            for (int i = 1; i < 5; i++) if (need[i] > need[big]) big = i;
            if (need[big] == 0) break;
            need[big]--;
        }
        return need;
    }

    // 이 패를 열 수 있으면 true. pay 는 물건별로 낼 개수, coin 은 대신 낼 엽전 수
    public static bool PayFor(GameState s, PlayerState p, Card card, out int[] pay, out int coin)
    {
        var need = Needs(s, p, card);
        pay = new int[5];
        coin = 0;
        for (int i = 0; i < 5; i++)
        {
            pay[i] = Math.Min(need[i], p.tok[i]);
            coin += need[i] - pay[i];
        }
        return coin <= p.tok[5];
    }

    public static bool CanPay(GameState s, PlayerState p, Card card)
    {
        int[] pay; int coin;
        return PayFor(s, p, card, out pay, out coin);
    }

    static void NewFair(GameState s)
    {
        int f = rng.Next(5);
        if (f == s.fair) f = (f + 1 + rng.Next(4)) % 5;   // 어제와 다른 물건으로
        s.fair = f;
        Say(s, "오늘의 장날은 " + GOODS[f] + "! " + GOODS[f] + " 패 값이 1개 쌉니다.");
    }

    static void FinishTurn(GameState s)
    {
        var p = s.Current;
        if (p.TokenCount() > HandLimit(p)) { s.pend = true; return; }
        s.pend = false;
        int k = -1;
        for (int i = 0; i < s.patrons.Count && k < 0; i++)
        {
            var req = PATRON_REQ[s.patrons[i]];
            bool ok = true;
            for (int g = 0; g < 5; g++) if (p.bon[g] < req[g]) ok = false;
            if (ok) k = i;
        }
        if (k >= 0)
        {
            int id = s.patrons[k];
            s.patrons.RemoveAt(k);
            p.pat.Add(id);
            p.pts += PATRON_FAME;
            Say(s, p.name + "님이 " + PATRONS[id] + "과 손잡았습니다. 명성 +" + PATRON_FAME + ", 능력: " + PATRON_PERK[id]);
        }
        if (p.pts >= s.goal && !s.final)
        {
            s.final = true;
            Say(s, p.name + "님이 명성 " + s.goal + "에 닿았습니다. 이번 바퀴가 마지막입니다.");
        }
        s.turn = (s.turn + 1) % s.players.Count;
        if (s.final && s.turn == 0) s.phase = "end";
        else if (s.turn == 0) NewFair(s);   // 한 바퀴 돌 때마다 장날 물건이 바뀜
    }

    // 아래 행동들은 잘못된 요청이면 이유를 돌려주고, 잘 되면 null 을 돌려줍니다.

    public static string Take(GameState s, List<int> sel)
    {
        var p = s.Current;
        if (s.pend) return "먼저 물건을 돌려놓으세요.";
        if (sel.Count == 0 || sel.Count > MaxKinds(p)) return "물건을 1~" + MaxKinds(p) + "개 고르세요.";
        foreach (int i in sel) if (i < 0 || i > 4) return "엽전은 가져올 수 없어요.";
        if (sel.Count == 2 && sel[0] == sel[1])
        {
            if (s.bank[sel[0]] < PairNeed(p)) return "같은 물건 2개는 창고에 " + PairNeed(p) + "개 이상 있을 때만 가져올 수 있어요.";
        }
        else
        {
            if (new HashSet<int>(sel).Count != sel.Count) return "서로 다른 물건을 고르세요.";
            foreach (int i in sel) if (s.bank[i] < 1) return "창고에 없는 물건이 있어요.";
        }
        var names = new List<string>();
        foreach (int i in sel) { s.bank[i]--; p.tok[i]++; names.Add(GOODS[i]); }
        Say(s, p.name + "님이 " + string.Join(", ", names.ToArray()) + "을(를) 떼 왔습니다.");
        FinishTurn(s);
        return null;
    }

    static void Refill(GameState s, int r, int c) { s.market[r][c] = Pop(s.decks[r]); }

    // resIdx >= 0 이면 외상 장부의 패, 아니면 장터 (r, c) 의 패
    public static string Buy(GameState s, int resIdx, int r, int c)
    {
        var p = s.Current;
        if (s.pend) return "먼저 물건을 돌려놓으세요.";
        int id = resIdx >= 0 ? (resIdx < p.res.Count ? p.res[resIdx] : -1) : s.market[r][c];
        if (id < 0) return "패가 없어요.";
        var card = CARDS[id];
        int[] pay; int coin;
        if (!PayFor(s, p, card, out pay, out coin)) return "물건이 모자라요.";
        for (int i = 0; i < 5; i++) { p.tok[i] -= pay[i]; s.bank[i] += pay[i]; }
        p.tok[5] -= coin; s.bank[5] += coin;
        p.bon[card.g]++; p.pts += card.p; p.n++;
        if (resIdx >= 0) p.res.RemoveAt(resIdx); else Refill(s, r, c);
        Say(s, p.name + "님이 " + GOODS[card.g] + " " + TIERS[card.t] + "을(를) 구입했습니다." + (card.p > 0 ? " 명성 +" + card.p : ""));
        FinishTurn(s);
        return null;
    }

    // deck >= 0 이면 그 단계 더미 맨 위 패, 아니면 장터 (r, c) 의 패
    public static string Reserve(GameState s, int deck, int r, int c)
    {
        var p = s.Current;
        if (s.pend) return "먼저 물건을 돌려놓으세요.";
        if (p.res.Count >= ReserveLimit(p)) return "외상은 " + ReserveLimit(p) + "장까지만 할 수 있어요.";
        int id;
        if (deck >= 0)
        {
            if (s.decks[deck].Count == 0) return "더미가 비었어요.";
            id = Pop(s.decks[deck]);
        }
        else
        {
            id = s.market[r][c];
            if (id < 0) return "패가 없어요.";
            Refill(s, r, c);
        }
        p.res.Add(id);
        if (s.bank[5] > 0) { s.bank[5]--; p.tok[5]++; }
        Say(s, p.name + "님이 " + TIERS[CARDS[id].t] + " 패를 외상으로 찜했습니다.");
        FinishTurn(s);
        return null;
    }

    public static string Return(GameState s, int i)
    {
        var p = s.Current;
        if (!s.pend) return "돌려놓을 필요가 없어요.";
        if (p.tok[i] < 1) return "그 물건이 없어요.";
        p.tok[i]--; s.bank[i]++;
        if (p.TokenCount() <= HandLimit(p)) FinishTurn(s);
        return null;
    }

    public static string Pass(GameState s)
    {
        if (s.pend) return "먼저 물건을 돌려놓으세요.";
        Say(s, s.Current.name + "님이 차례를 넘겼습니다.");
        FinishTurn(s);
        return null;
    }

    // 방장이 자리를 비운 사람의 차례를 넘길 때
    public static string ForceSkip(GameState s)
    {
        var p = s.Current;
        while (p.TokenCount() > HandLimit(p))
        {
            int g = 0;
            for (int i = 1; i < 6; i++) if (p.tok[i] > p.tok[g]) g = i;
            p.tok[g]--; s.bank[g]++;
        }
        s.pend = false;
        Say(s, "방장이 " + p.name + "님 차례를 넘겼습니다.");
        FinishTurn(s);
        return null;
    }

    public static List<PlayerState> Ranking(GameState s)
    {
        var l = new List<PlayerState>(s.players);
        l.Sort((a, b) => b.pts != a.pts ? b.pts.CompareTo(a.pts) : a.n.CompareTo(b.n));
        return l;
    }
}
