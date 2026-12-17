// Quaker 3D internet lobby: a tiny list of games that are open to join.
//   POST /announce  a host says "my game is open" (send it every ~15 s; entries expire after 50 s)
//   GET  /list      the games that are open right now
// The host's address is the one the request came from, so nobody can list someone else's computer.
// The list lives in the memory of one Durable Object: nothing is stored on disk, and it is empty again after a restart.

const TTL_MS = 50000, MAX_GAMES = 200;
const clamp = (v, lo, hi) => Math.max(lo, Math.min(hi, Number.isFinite(v) ? Math.trunc(v) : lo));
const json = (obj, status = 200) => new Response(JSON.stringify(obj), { status, headers: { "content-type": "application/json", "cache-control": "no-store" } });
const IPV4 = /^(25[0-5]|2[0-4]\d|1?\d?\d)(\.(25[0-5]|2[0-4]\d|1?\d?\d)){3}$/;

export class Lobby {
  constructor(state, env) { this.games = new Map(); }

  async fetch(req) {
    const url = new URL(req.url), now = Date.now();
    for (const [k, g] of this.games) if (now - g.t > TTL_MS) this.games.delete(k);

    if (req.method === "GET" && url.pathname === "/list") {
      const games = [...this.games.values()].map(({ name, mode, level, players, diff, ip, port }) => ({ name, mode, level, players, diff, ip, port }));
      return json({ games });
    }

    if (req.method === "POST" && url.pathname === "/announce") {
      let b;
      try { b = await req.json(); } catch { return json({ error: "bad json" }, 400); }
      let ip = req.headers.get("CF-Connecting-IP") || "";
      // players join over IPv4; if this request came in over IPv6 the host tells us its IPv4 address
      if (!IPV4.test(ip)) ip = typeof b.ip4 === "string" && IPV4.test(b.ip4) ? b.ip4 : "";
      if (!ip) return json({ error: "no IPv4 address" }, 400);
      const port = clamp(Number(b.port), 1024, 65535);
      const game = {
        name: String(b.name ?? "Player").replace(/[^\x20-\x7e]/g, "").trim().slice(0, 16) || "Player",
        mode: b.mode === 1 ? 1 : 0, level: clamp(Number(b.level), 0, 99), players: clamp(Number(b.players), 1, 8), diff: clamp(Number(b.diff), 0, 2),
        ip, port, t: now,
      };
      const key = ip + ":" + port;
      if (!this.games.has(key) && this.games.size >= MAX_GAMES) return json({ error: "lobby full" }, 503);
      this.games.set(key, game);
      return json({ ok: true });
    }

    return json({ error: "not found" }, 404);
  }
}

export default {
  async fetch(req, env) {
    return env.LOBBY.get(env.LOBBY.idFromName("main")).fetch(req);
  },
};
