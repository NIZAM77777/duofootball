// Bridge to the CrazyGames HTML5 SDK v3. The page (WebGLTemplates/CrazyGames/index.html) loads and initialises
// the SDK before Unity starts and leaves it in window.__mfrCg (null when the game runs anywhere else), so every
// call here can be synchronous and is a safe no-op without the SDK.
mergeInto(LibraryManager.library, {
  $MfrCg: {
    sdk: function () { return window.__mfrCg || null; },
    str: function (s) {
      if (s === null || s === undefined) return 0;
      s = String(s);
      var n = lengthBytesUTF8(s) + 1, p = _malloc(n);
      stringToUTF8(s, p, n);
      return p;
    },
    // The room code from an invite: CrazyGames invite params, or ?room= on any other site.
    inviteRoom: function () {
      try {
        var sdk = MfrCg.sdk();
        if (sdk && sdk.game && sdk.game.inviteParams && sdk.game.inviteParams.room) return String(sdk.game.inviteParams.room);
        var q = new URLSearchParams(window.location.search);
        return q.get('room');
      } catch (e) { return null; }
    }
  },

  CG_Available__deps: ['$MfrCg'],
  CG_Available: function () { return MfrCg.sdk() ? 1 : 0; },

  CG_GameCall__deps: ['$MfrCg'],
  CG_GameCall: function (namePtr) {
    var sdk = MfrCg.sdk(), name = UTF8ToString(namePtr);
    try { if (sdk && sdk.game[name]) sdk.game[name](); } catch (e) { console.warn('[MFR] CrazyGames ' + name, e); }
  },

  CG_MidgameAd__deps: ['$MfrCg'],
  CG_MidgameAd: function (objPtr) {
    var obj = UTF8ToString(objPtr), sdk = MfrCg.sdk(), finished = false;
    var done = function (ok) { if (finished) return; finished = true; SendMessage(obj, 'OnAdDone', ok ? '1' : '0'); };
    if (!sdk) { done(false); return; }
    try {
      sdk.ad.requestAd('midgame', {
        adStarted: function () { SendMessage(obj, 'OnAdStarted', ''); },
        adFinished: function () { done(true); },
        adError: function () { done(false); }
      });
    } catch (e) { done(false); }
  },

  // ---- multiplayer: invites and room data

  CG_InviteRoom__deps: ['$MfrCg'],
  CG_InviteRoom: function () { return MfrCg.str(MfrCg.inviteRoom()); },

  CG_InstantMultiplayer__deps: ['$MfrCg'],
  CG_InstantMultiplayer: function () {
    var sdk = MfrCg.sdk();
    try { return sdk && sdk.game.isInstantMultiplayer ? 1 : 0; } catch (e) { return 0; }
  },

  // A link that opens the game straight into this room.
  CG_InviteLink__deps: ['$MfrCg'],
  CG_InviteLink: function (codePtr) {
    var code = UTF8ToString(codePtr), sdk = MfrCg.sdk();
    try { if (sdk) return MfrCg.str(sdk.game.inviteLink({ room: code })); } catch (e) {}
    var u = new URL(window.location.href);
    u.searchParams.set('room', code);
    u.hash = '';
    return MfrCg.str(u.toString());
  },

  CG_UpdateRoom__deps: ['$MfrCg'],
  CG_UpdateRoom: function (codePtr, joinable) {
    var sdk = MfrCg.sdk();
    if (!sdk || !sdk.game.updateRoom) return;
    var code = UTF8ToString(codePtr);
    try { sdk.game.updateRoom({ roomId: 'mfr-' + code, isJoinable: joinable !== 0, inviteParams: { room: code } }); } catch (e) {}
  },

  CG_LeftRoom__deps: ['$MfrCg'],
  CG_LeftRoom: function () {
    var sdk = MfrCg.sdk();
    try { if (sdk && sdk.game.leftRoom) sdk.game.leftRoom(); } catch (e) {}
  },

  // A friend's invite clicked while the game is already open: Unity gets OnJoinRoom(code).
  CG_ListenJoinRoom__deps: ['$MfrCg'],
  CG_ListenJoinRoom: function (objPtr) {
    var obj = UTF8ToString(objPtr), sdk = MfrCg.sdk();
    if (!sdk || !sdk.game.addJoinRoomListener) return;
    try {
      sdk.game.addJoinRoomListener(function (params) {
        if (params && params.room) SendMessage(obj, 'OnJoinRoom', String(params.room));
      });
    } catch (e) {}
  },

  // ---- player, device, settings, saves

  CG_Username__deps: ['$MfrCg'],
  CG_Username: function (objPtr) {
    var obj = UTF8ToString(objPtr), sdk = MfrCg.sdk();
    if (!sdk || !sdk.user) return;
    try {
      var send = function (u) { if (u && u.username) SendMessage(obj, 'OnUser', String(u.username)); };
      Promise.resolve(sdk.user.getUser()).then(send, function () {});
      if (sdk.user.addAuthListener) sdk.user.addAuthListener(send);
    } catch (e) {}
  },

  CG_DeviceType__deps: ['$MfrCg'],
  CG_DeviceType: function () {
    var sdk = MfrCg.sdk();
    try { return MfrCg.str(sdk && sdk.user.systemInfo ? sdk.user.systemInfo.device.type : ''); } catch (e) { return MfrCg.str(''); }
  },

  CG_Muted__deps: ['$MfrCg'],
  CG_Muted: function () {
    var sdk = MfrCg.sdk();
    try { return sdk && sdk.game.settings && sdk.game.settings.muteAudio ? 1 : 0; } catch (e) { return 0; }
  },

  CG_DataGet__deps: ['$MfrCg'],
  CG_DataGet: function (keyPtr) {
    var sdk = MfrCg.sdk();
    try { return sdk && sdk.data ? MfrCg.str(sdk.data.getItem(UTF8ToString(keyPtr))) : 0; } catch (e) { return 0; }
  },

  CG_DataSet__deps: ['$MfrCg'],
  CG_DataSet: function (keyPtr, valuePtr) {
    var sdk = MfrCg.sdk();
    try { if (sdk && sdk.data) sdk.data.setItem(UTF8ToString(keyPtr), UTF8ToString(valuePtr)); } catch (e) {}
  },

  // Clipboard: the async API first, the old textarea trick if the browser refuses.
  CG_Copy: function (textPtr) {
    var text = UTF8ToString(textPtr);
    var fallback = function () {
      try {
        var ta = document.createElement('textarea');
        ta.value = text; ta.style.position = 'fixed'; ta.style.opacity = '0';
        document.body.appendChild(ta); ta.select(); document.execCommand('copy'); ta.remove();
      } catch (e) {}
    };
    try {
      if (navigator.clipboard && navigator.clipboard.writeText) navigator.clipboard.writeText(text).catch(fallback);
      else fallback();
    } catch (e) { fallback(); }
  }
});
