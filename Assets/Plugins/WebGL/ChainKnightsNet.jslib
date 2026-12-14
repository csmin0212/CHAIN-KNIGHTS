// 웹 빌드의 브라우저 다리 (C# 쪽: Client/Net/PlazaLink.WebGL.cs, Client/Web/WebBridge.cs).
// 광장 서버 웹소켓 · 주소창 인자 · 저장 동기화 · 한글 입력 칸.
mergeInto(LibraryManager.library, {

  // ───────── 광장 웹소켓 ─────────
  // 상태: 0 붙는 중 · 1 열림 · 3 닫힘. 받은 메시지는 큐에 쌓아 두고 C#이 매 프레임 꺼낸다.

  CKWS_Open: function (urlPtr) {
    var url = UTF8ToString(urlPtr);
    if (!/^wss?:\/\//i.test(url)) {
      var secure = typeof location !== 'undefined' && location.protocol === 'https:';
      url = (secure ? 'wss://' : 'ws://') + url;
    }
    if (!Module.ckws) Module.ckws = { next: 1, socks: {} };
    var id = Module.ckws.next++;
    var entry = { ws: null, state: 0, queue: [], error: '' };
    Module.ckws.socks[id] = entry;
    try {
      var ws = new WebSocket(url);
      ws.binaryType = 'arraybuffer';
      ws.onopen = function () { entry.state = 1; };
      ws.onmessage = function (e) {
        if (e.data instanceof ArrayBuffer) entry.queue.push(new Uint8Array(e.data));
      };
      ws.onerror = function () { if (!entry.error) entry.error = 'websocket error'; };
      ws.onclose = function (e) {
        entry.state = 3;
        if (!entry.error) entry.error = 'closed ' + e.code;
      };
      entry.ws = ws;
    } catch (err) {
      entry.state = 3;
      entry.error = '' + err;
    }
    return id;
  },

  CKWS_State: function (id) {
    var e = Module.ckws && Module.ckws.socks[id];
    return e ? e.state : 3;
  },

  CKWS_Send: function (id, ptr, len) {
    var e = Module.ckws && Module.ckws.socks[id];
    if (!e || e.state !== 1 || !e.ws) return 0;
    try {
      e.ws.send(HEAPU8.slice(ptr, ptr + len));
      return 1;
    } catch (err) {
      e.error = '' + err;
      return 0;
    }
  },

  CKWS_PeekSize: function (id) {
    var e = Module.ckws && Module.ckws.socks[id];
    if (!e || e.queue.length === 0) return -1;
    return e.queue[0].length;
  },

  CKWS_Receive: function (id, ptr, cap) {
    var e = Module.ckws && Module.ckws.socks[id];
    if (!e || e.queue.length === 0) return 0;
    var m = e.queue.shift();
    var n = Math.min(m.length, cap);
    HEAPU8.set(m.subarray(0, n), ptr);
    return n;
  },

  CKWS_Error: function (id) {
    var e = Module.ckws && Module.ckws.socks[id];
    var s = e && e.error ? e.error : '';
    var size = lengthBytesUTF8(s) + 1;
    var buf = _malloc(size);
    stringToUTF8(s, buf, size);
    return buf;
  },

  // 탭이 뒤로 가면 브라우저가 게임 루프를 멈춘다: 서버의 무응답 끊김(45초) 전에 JS가 대신 핑을 보낸다
  CKWS_KeepAlive: function (id, ptr, len, intervalMs) {
    var e = Module.ckws && Module.ckws.socks[id];
    if (!e) return;
    var ping = HEAPU8.slice(ptr, ptr + len);
    if (e.timer) clearInterval(e.timer);
    e.timer = setInterval(function () {
      if (e.state === 1 && e.ws && document.hidden) { try { e.ws.send(ping); } catch (err) { } }
    }, intervalMs);
  },

  CKWS_Close: function (id) {
    var e = Module.ckws && Module.ckws.socks[id];
    if (!e) return;
    if (e.timer) clearInterval(e.timer);
    try { if (e.ws) e.ws.close(); } catch (err) { }
    delete Module.ckws.socks[id];
  },

  // ───────── 주소창 인자 (?server=wss://...&lang=en) ─────────

  CKWeb_Query: function (namePtr) {
    var name = UTF8ToString(namePtr);
    var value = '';
    try {
      var params = new URLSearchParams(window.location.search);
      value = params.get(name) || '';
    } catch (err) { }
    var size = lengthBytesUTF8(value) + 1;
    var buf = _malloc(size);
    stringToUTF8(value, buf, size);
    return buf;
  },

  // ───────── 저장 동기화 ─────────
  // persistentDataPath(/idbfs/...)에 쓴 파일을 IndexedDB로 내보낸다. 안 하면 새로 고침에 저장이 날아갈 수 있다.

  CKWeb_SyncFs: function () {
    try {
      FS.syncfs(false, function (err) { if (err) console.warn('[ck] syncfs', err); });
    } catch (err) { }
  },

  // ───────── 한글 입력 칸 ─────────
  // 유니티 웹 빌드의 입력 칸은 한글 조합(IME)을 받지 못한다. 칸을 누르면 같은 자리에 진짜 HTML 입력 칸을 띄워
  // 브라우저가 조합하게 하고, 글자가 바뀔 때마다 C#이 꺼내 간다 (CKInput_Value · CKInput_State).
  // 상태: 0 닫힘 · 1 입력 중 · 2 Enter로 확정 · 3 Esc로 취소

  CKInput_Open: function (valuePtr, x, y, w, h, maxLength, fontPx) {
    var value = UTF8ToString(valuePtr);
    if (!Module.ckinput) Module.ckinput = { el: null, state: 0 };
    var box = Module.ckinput;
    var canvas = Module.canvas || document.querySelector('canvas');
    var rect = canvas.getBoundingClientRect();
    var sx = rect.width / canvas.width, sy = rect.height / canvas.height;
    if (!box.el) {
      var el = document.createElement('input');
      el.type = 'text';
      el.autocomplete = 'off';
      el.spellcheck = false;
      el.style.position = 'fixed';
      el.style.zIndex = '1000';
      el.style.boxSizing = 'border-box';
      el.style.border = '2px solid #D9A64B';
      el.style.borderRadius = '6px';
      el.style.background = 'rgba(17,19,26,0.96)';
      el.style.color = '#F2ECE0';
      el.style.padding = '0 12px';
      el.style.outline = 'none';
      el.style.fontFamily = "'Noto Sans KR', 'Malgun Gothic', sans-serif";
      el.addEventListener('keydown', function (e) {
        if (e.key === 'Enter' && !e.isComposing) { box.state = 2; e.preventDefault(); }
        else if (e.key === 'Escape') { box.state = 3; e.preventDefault(); }
        e.stopPropagation();
      });
      el.addEventListener('keyup', function (e) { e.stopPropagation(); });
      el.addEventListener('keypress', function (e) { e.stopPropagation(); });
      el.addEventListener('blur', function () { if (box.state === 1) box.state = 2; });
      document.body.appendChild(el);
      box.el = el;
    }
    var input = box.el;
    input.maxLength = maxLength > 0 ? maxLength : 524288;
    input.value = value;
    input.style.left = (rect.left + x * sx) + 'px';
    input.style.top = (rect.top + y * sy) + 'px';
    input.style.width = Math.max(80, w * sx) + 'px';
    input.style.height = Math.max(28, h * sy) + 'px';
    input.style.fontSize = Math.max(14, fontPx * sy) + 'px';
    input.style.display = 'block';
    box.state = 1;
    setTimeout(function () { input.focus(); input.setSelectionRange(input.value.length, input.value.length); }, 0);
  },

  CKInput_Value: function () {
    var box = Module.ckinput;
    var s = box && box.el ? box.el.value : '';
    var size = lengthBytesUTF8(s) + 1;
    var buf = _malloc(size);
    stringToUTF8(s, buf, size);
    return buf;
  },

  CKInput_State: function () {
    var box = Module.ckinput;
    return box ? box.state : 0;
  },

  CKInput_Close: function () {
    var box = Module.ckinput;
    if (!box || !box.el) return;
    box.state = 0;
    box.el.style.display = 'none';
    box.el.blur();
    var canvas = Module.canvas || document.querySelector('canvas');
    if (canvas) canvas.focus();
  }
});
