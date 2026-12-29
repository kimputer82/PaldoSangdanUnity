# 웹 빌드의 index.html 을 손봅니다: 게임을 브라우저 창에 꽉 채우고, 처음 누를 때 전체 화면으로 들어갑니다.
# 사용:  python3 tools/patch-web.py docs/index.html      (빌드를 docs 로 복사한 뒤 매번 실행)
import sys
p = sys.argv[1]
h = open(p, encoding="utf8").read()
if "paldo-full" in h:
    print("already patched"); sys.exit(0)
css = '''    <style id="paldo-full">
      html, body { margin: 0; height: 100%; overflow: hidden; background: #ecdfc8; }
      #unity-container.unity-desktop { position: fixed !important; left: 0 !important; top: 0 !important; transform: none !important; width: 100vw; height: 100vh; }
      #unity-fullscreen-container { width: 100vw !important; height: 100vh !important; }
      #unity-canvas { background: #ecdfc8 !important; }
      #unity-footer { display: none !important; }
    </style>
'''
js = '''    <script id="paldo-fs">
      // 브라우저는 사용자가 누르기 전에는 전체 화면을 허락하지 않습니다. 그래서 처음 누르는 순간에 들어갑니다.
      // 페이지 전체를 전체 화면으로 만들어야 한글 입력 칸(게임 위에 겹쳐 뜨는 칸)도 함께 보입니다.
      (function () {
        var done = false;
        function go() {
          if (done) return;
          done = true;
          var el = document.documentElement;
          var f = el.requestFullscreen || el.webkitRequestFullscreen;
          if (!f) return;
          try { var r = f.call(el); if (r && r.catch) r.catch(function () {}); } catch (e) {}
        }
        window.addEventListener("pointerdown", go, true);
      })();
    </script>
'''
assert h.count("</head>") == 1 and h.count("</body>") == 1
h = h.replace("<title>Unity Web Player | ", "<title>").replace('<html lang="en-us">', '<html lang="ko">')
h = h.replace("</head>", css + "  </head>").replace("</body>", js + "  </body>")
open(p, "w", encoding="utf8").write(h)
print("patched", p)
