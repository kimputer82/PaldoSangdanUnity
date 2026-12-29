// 웹 빌드에서 한글을 입력하기 위한 다리.
// 유니티의 입력 칸은 브라우저에서 한글 조합(IME)을 받지 못해서, 그 자리에 진짜 HTML 입력 칸을 겹쳐 띄웁니다.
// x, y, w, h 는 게임 화면(canvas)에 대한 비율(0~1)입니다.
mergeInto(LibraryManager.library, {
  PaldoOpenInput: function (goPtr, valuePtr, maxLen, x, y, w, h) {
    var go = UTF8ToString(goPtr);
    var value = UTF8ToString(valuePtr);
    var send = function (method, text) {
      var fn = (typeof SendMessage === "function") ? SendMessage : Module.SendMessage;
      fn(go, method, text);
    };
    var canvas = Module.canvas || document.querySelector("canvas");
    var old = document.getElementById("paldo-input");
    if (old && old.parentNode) old.parentNode.removeChild(old);

    var r = canvas.getBoundingClientRect();
    var el = document.createElement("input");
    el.id = "paldo-input";
    el.type = "text";
    el.value = value;
    el.maxLength = maxLen;
    el.autocomplete = "off";
    el.spellcheck = false;
    var ph = h * r.height;
    var s = el.style;
    s.position = "fixed";
    s.left = (r.left + x * r.width) + "px";
    s.top = (r.top + y * r.height) + "px";
    s.width = (w * r.width) + "px";
    s.height = ph + "px";
    s.boxSizing = "border-box";
    s.fontSize = Math.max(12, ph * 0.46) + "px";
    s.padding = "0 " + (ph * 0.2) + "px";
    s.border = Math.max(2, ph * 0.04) + "px solid #7c4e2c";
    s.borderRadius = (ph * 0.19) + "px";
    s.background = "#ffffff";
    s.color = "#26212a";
    s.outline = "none";
    s.zIndex = "1000";
    s.fontFamily = "'Malgun Gothic','Apple SD Gothic Neo','Noto Sans KR',sans-serif";
    document.body.appendChild(el);

    var closed = false;
    var close = function () {
      if (closed) return;
      closed = true;
      var text = el.value;
      if (el.parentNode) el.parentNode.removeChild(el);
      send("OnWebNameDone", text);
    };
    el.addEventListener("input", function () { send("OnWebNameChanged", el.value); });
    el.addEventListener("compositionend", function () { send("OnWebNameChanged", el.value); });
    el.addEventListener("keydown", function (e) {
      e.stopPropagation();
      if (e.key === "Enter" && !e.isComposing) { e.preventDefault(); el.blur(); }
    });
    el.addEventListener("keyup", function (e) { e.stopPropagation(); });
    el.addEventListener("keypress", function (e) { e.stopPropagation(); });
    el.addEventListener("blur", close);
    setTimeout(function () {
      el.focus();
      try { el.setSelectionRange(el.value.length, el.value.length); } catch (err) {}
    }, 0);
  }
});
