// Goal Rush Arena - browser-to-browser match transport.
//
// Friends play peer to peer over WebRTC data channels: the host's browser runs the match (exactly like the app's
// host), friends connect straight to it. A tiny signalling client talks to a PeerJS-protocol broker only to swap the
// connection offers; no game data passes through it. (The broker only relays OFFER/ANSWER/CANDIDATE payloads
// that carry PeerJS's `type: 'data'` and `connectionId` fields, so ours do.) Each player gets two channels to the host: "r" (ordered,
// reliable: lobby, inputs that must arrive) and "u" (unordered, no retransmits: match snapshots).
//
// Unity polls events with MfrNet.poll(); nothing calls back into Unity, so there are no timing surprises.
(function () {
  'use strict';

  var CONFIG = {
    // The free public PeerJS broker. To run your own: `npx peerjs --port 9000` and point host/port/path at it.
    host: '0.peerjs.com', port: 443, path: '/', key: 'peerjs', secure: true,
    ice: [{ urls: 'stun:stun.l.google.com:19302' }, { urls: 'stun:stun1.l.google.com:19302' }],
    connectTimeoutMs: 20000,
    heartbeatMs: 5000,
    prefix: 'mfr-rivals-'
  };

  // Event types shared with WebPeer.cs.
  var EV = { READY: 1, CONNECTED: 2, DISCONNECTED: 3, DATA: 4, ERROR: 5 };
  // Error codes.
  var ERR = { ID_TAKEN: 1, SIGNAL: 2, UNREACHABLE: 3 };

  var state = null; // the one active role: { role, ws, id, peers, ... }
  var queue = [];

  function push(type, conn, data) { queue.push({ type: type, conn: conn | 0, data: data || null }); }
  function token() { return Math.random().toString(36).slice(2, 12); }

  function openSignal(id, onOpen) {
    var url = (CONFIG.secure ? 'wss://' : 'ws://') + CONFIG.host + ':' + CONFIG.port + CONFIG.path + 'peerjs?key=' +
      encodeURIComponent(CONFIG.key) + '&id=' + encodeURIComponent(id) + '&token=' + token() + '&version=1.5.4';
    var ws;
    try { ws = new WebSocket(url); } catch (e) { push(EV.ERROR, 0, ERR.SIGNAL); return null; }
    var s = state;
    ws.onmessage = function (m) {
      if (state !== s) return;
      var msg; try { msg = JSON.parse(m.data); } catch (e) { return; }
      switch (msg.type) {
        case 'OPEN': onOpen(); break;
        case 'ID-TAKEN': push(EV.ERROR, 0, ERR.ID_TAKEN); break;
        case 'ERROR': case 'INVALID-KEY': push(EV.ERROR, 0, ERR.SIGNAL); break;
        case 'EXPIRE': if (s.role === 'client') push(EV.ERROR, 0, ERR.UNREACHABLE); break;
        default: if (s.onSignal) s.onSignal(msg);
      }
    };
    ws.onerror = function () { if (state === s && !s.ready) push(EV.ERROR, 0, ERR.SIGNAL); };
    ws.onclose = function () { if (state === s) s.wsClosed = true; };
    s.heartbeat = setInterval(function () { signal({ type: 'HEARTBEAT' }); }, CONFIG.heartbeatMs);
    return ws;
  }

  function signal(msg) {
    if (state && state.ws && state.ws.readyState === 1) state.ws.send(JSON.stringify(msg));
  }

  function newPc(peer) {
    var pc = new RTCPeerConnection({ iceServers: CONFIG.ice });
    pc.onicecandidate = function (e) {
      if (e.candidate) signal({ type: 'CANDIDATE', dst: peer.remote, payload: { candidate: e.candidate, type: 'data', connectionId: peer.sid } });
    };
    pc.onconnectionstatechange = function () {
      var st = pc.connectionState;
      if (st === 'failed' || st === 'closed') drop(peer);
      // "disconnected" can heal on its own; give it a few seconds before calling the player gone.
      clearTimeout(peer.grace);
      if (st === 'disconnected') peer.grace = setTimeout(function () { if (pc.connectionState !== 'connected') drop(peer); }, 5000);
    };
    return pc;
  }

  function addCandidate(peer, c) {
    if (!peer.pc.remoteDescription) { peer.pending.push(c); return; }
    peer.pc.addIceCandidate(c).catch(function () {});
  }

  function flushCandidates(peer) {
    var list = peer.pending; peer.pending = [];
    list.forEach(function (c) { peer.pc.addIceCandidate(c).catch(function () {}); });
  }

  function wire(peer, ch) {
    ch.binaryType = 'arraybuffer';
    if (ch.label === 'u') peer.u = ch; else peer.r = ch;
    ch.onopen = function () {
      if (ch.label === 'r' && !peer.open) {
        peer.open = true;
        clearTimeout(peer.timer);
        push(EV.CONNECTED, peer.conn);
      }
    };
    ch.onmessage = function (e) {
      if (state && peer.open) push(EV.DATA, peer.conn, new Uint8Array(e.data));
    };
    ch.onclose = function () { if (ch.label === 'r') drop(peer); };
  }

  function drop(peer) {
    if (peer.dead) return;
    peer.dead = true;
    clearTimeout(peer.timer);
    clearTimeout(peer.grace);
    try { peer.pc.close(); } catch (e) {}
    if (state && state.peers) delete state.peers[peer.remote];
    if (peer.open) push(EV.DISCONNECTED, peer.conn);
    else if (state && state.role === 'client') push(EV.ERROR, 0, ERR.UNREACHABLE);
  }

  function close() {
    if (!state) return;
    var s = state;
    state = null;
    clearInterval(s.heartbeat);
    Object.keys(s.peers || {}).forEach(function (k) {
      var p = s.peers[k]; p.dead = true; clearTimeout(p.timer);
      try { p.pc.close(); } catch (e) {}
    });
    try { if (s.ws) s.ws.close(); } catch (e) {}
    queue = [];
  }

  var MfrNet = {
    supported: function () { return typeof RTCPeerConnection === 'function' && typeof WebSocket === 'function'; },

    // Opens a room: friends reach this browser as "<prefix><room>". READY when listed, ERROR ID_TAKEN if in use.
    host: function (room) {
      close();
      var s = state = { role: 'host', id: CONFIG.prefix + room, peers: {}, next: 1 };
      s.onSignal = function (msg) {
        var src = msg.src, p = s.peers[src];
        if (msg.type === 'OFFER') {
          if (p) drop(p);
          p = s.peers[src] = { remote: src, sid: msg.payload.connectionId, conn: s.next++, pending: [], open: false };
          p.pc = newPc(p);
          p.pc.ondatachannel = function (e) { wire(p, e.channel); };
          p.pc.setRemoteDescription(msg.payload.sdp)
            .then(function () { flushCandidates(p); return p.pc.createAnswer(); })
            .then(function (a) { return p.pc.setLocalDescription(a); })
            .then(function () { signal({ type: 'ANSWER', dst: src, payload: { sdp: p.pc.localDescription, type: 'data', connectionId: p.sid, label: 'r', reliable: true, serialization: 'raw', browser: 'mfr' } }); })
            .catch(function () { drop(p); });
          p.timer = setTimeout(function () { if (!p.open) drop(p); }, CONFIG.connectTimeoutMs);
        } else if (msg.type === 'CANDIDATE' && p && msg.payload.connectionId === p.sid) {
          addCandidate(p, msg.payload.candidate);
        } else if (msg.type === 'LEAVE' && p) {
          drop(p);
        }
      };
      s.ws = openSignal(s.id, function () { s.ready = true; push(EV.READY, 0); });
    },

    // Joins a friend's room. CONNECTED (conn 0) when the channels are up, ERROR UNREACHABLE if that fails.
    join: function (room) {
      close();
      var s = state = { role: 'client', id: CONFIG.prefix + 'p-' + token(), peers: {} };
      var p = { remote: CONFIG.prefix + room, sid: 'dc_' + token(), conn: 0, pending: [], open: false };
      s.peers[p.remote] = p;
      s.onSignal = function (msg) {
        if (msg.src !== p.remote || !msg.payload || msg.payload.connectionId !== p.sid) return;
        if (msg.type === 'ANSWER') {
          p.pc.setRemoteDescription(msg.payload.sdp).then(function () { flushCandidates(p); }).catch(function () { drop(p); });
        } else if (msg.type === 'CANDIDATE') addCandidate(p, msg.payload.candidate);
      };
      s.ws = openSignal(s.id, function () {
        s.ready = true;
        p.pc = newPc(p);
        wire(p, p.pc.createDataChannel('r', { ordered: true }));
        wire(p, p.pc.createDataChannel('u', { ordered: false, maxRetransmits: 0 }));
        p.pc.createOffer()
          .then(function (o) { return p.pc.setLocalDescription(o); })
          .then(function () { signal({ type: 'OFFER', dst: p.remote, payload: { sdp: p.pc.localDescription, type: 'data', connectionId: p.sid, label: 'r', reliable: true, serialization: 'raw', browser: 'mfr' } }); })
          .catch(function () { drop(p); });
      });
      p.timer = setTimeout(function () { if (!p.open) drop(p); }, CONFIG.connectTimeoutMs);
    },

    send: function (conn, bytes, reliable) {
      if (!state) return;
      var p = null;
      for (var k in state.peers) if (state.peers[k].conn === conn) { p = state.peers[k]; break; }
      if (!p || !p.open) return;
      var ch = (!reliable && p.u && p.u.readyState === 'open') ? p.u : p.r;
      try {
        // Snapshots are worthless once stale: skip them rather than pile up behind a slow link.
        if (!reliable && ch.bufferedAmount > 64 * 1024) return;
        if (ch.readyState === 'open') ch.send(bytes);
      } catch (e) {}
    },

    kick: function (conn) {
      if (!state) return;
      for (var k in state.peers) if (state.peers[k].conn === conn) { drop(state.peers[k]); return; }
    },

    // Next event, or null: { type, conn, data }.
    poll: function () { return queue.length ? queue.shift() : null; },

    close: close,
    config: CONFIG,
    EV: EV,
    ERR: ERR
  };

  // Leaving the page (tab closed, reload): close the channels so the other side hears it at once.
  window.addEventListener('pagehide', close);

  window.MfrNet = MfrNet;
})();
