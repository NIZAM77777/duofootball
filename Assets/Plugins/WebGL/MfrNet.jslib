// Unity side of the browser match transport (window.MfrNet, from mfrnet.js in the page template).
// Unity polls; nothing here calls back into C#.
mergeInto(LibraryManager.library, {
  // A number that is the same for one browser tab (it survives a reload) and different in every other tab.
  // Two tabs of one browser share the saved profile, so this keeps them apart as two players.
  MfrNet_TabSalt: function () {
    try {
      var v = parseInt(sessionStorage.getItem('mfr.tab') || '0', 10);
      if (!v) {
        v = 1 + Math.floor(Math.random() * 2147483000);
        sessionStorage.setItem('mfr.tab', String(v));
      }
      return v;
    } catch (e) {
      if (!window.__mfrTab) window.__mfrTab = 1 + Math.floor(Math.random() * 2147483000);
      return window.__mfrTab;
    }
  },

  MfrNet_Supported: function () {
    return (window.MfrNet && window.MfrNet.supported()) ? 1 : 0;
  },

  MfrNet_Host: function (roomPtr) {
    if (window.MfrNet) window.MfrNet.host(UTF8ToString(roomPtr));
  },

  MfrNet_Join: function (roomPtr) {
    if (window.MfrNet) window.MfrNet.join(UTF8ToString(roomPtr));
  },

  MfrNet_Send: function (conn, ptr, len, reliable) {
    if (window.MfrNet) window.MfrNet.send(conn, HEAPU8.slice(ptr, ptr + len), reliable !== 0);
  },

  MfrNet_Kick: function (conn) {
    if (window.MfrNet) window.MfrNet.kick(conn);
  },

  MfrNet_Close: function () {
    if (window.MfrNet) window.MfrNet.close();
  },

  // Writes the next event into header [type, conn, code] and its bytes into buf.
  // Returns the byte count, -1 when the queue is empty, -2 when a message didn't fit (it is dropped).
  MfrNet_Poll: function (header, buf, cap) {
    var e = window.MfrNet ? window.MfrNet.poll() : null;
    if (!e) return -1;
    var h = header >> 2;
    HEAP32[h] = e.type;
    HEAP32[h + 1] = e.conn;
    HEAP32[h + 2] = (typeof e.data === 'number') ? e.data : 0;
    if (e.data && typeof e.data !== 'number') {
      if (e.data.length > cap) return -2;
      HEAPU8.set(e.data, buf);
      return e.data.length;
    }
    return 0;
  }
});
