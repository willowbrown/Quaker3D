// node test.mjs : checks the lobby rules without needing Cloudflare
import assert from "node:assert/strict";
import { Lobby } from "./worker.js";

const lobby = new Lobby({}, {});
const call = async (method, path, body, ip = "203.0.113.7") => {
  const headers = new Headers(); if (ip) headers.set("CF-Connecting-IP", ip);
  const r = await lobby.fetch(new Request("http://lobby" + path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) }));
  return { status: r.status, data: await r.json() };
};

let r = await call("GET", "/list"); assert.deepEqual(r.data.games, []);

r = await call("POST", "/announce", { name: "Wil's é Game that is far too long", mode: 1, level: 4, players: 3, diff: 2, port: 7777 });
assert.equal(r.status, 200);
r = await call("GET", "/list");
assert.equal(r.data.games.length, 1);
assert.equal(r.data.games[0].ip, "203.0.113.7");                 // taken from the connection
assert.equal(r.data.games[0].name.length <= 16, true);
assert.equal(r.data.games[0].mode, 1);
assert.equal(r.data.games[0].players, 3);

// announcing again updates the same entry; it does not add a second one
await call("POST", "/announce", { name: "Wil", mode: 0, level: 5, players: 4, diff: 1, port: 7777 });
r = await call("GET", "/list"); assert.equal(r.data.games.length, 1); assert.equal(r.data.games[0].level, 5);

// a client cannot list somebody else's address
await call("POST", "/announce", { name: "Liar", port: 7777, ip: "198.51.100.9", ip4: "198.51.100.9" }, "203.0.113.50");
r = await call("GET", "/list"); assert.equal(r.data.games.some(g => g.ip === "198.51.100.9"), false);

// IPv6 request: needs the host's own IPv4 address
r = await call("POST", "/announce", { name: "V6", port: 7777 }, "2001:db8::1"); assert.equal(r.status, 400);
r = await call("POST", "/announce", { name: "V6", port: 7777, ip4: "192.0.2.44" }, "2001:db8::1"); assert.equal(r.status, 200);
r = await call("POST", "/announce", { name: "V6", port: 7777, ip4: "not an ip" }, "2001:db8::1"); assert.equal(r.status, 400);

// junk is clamped or refused
r = await call("POST", "/announce", { name: "X", port: 80, players: 99, level: -5, diff: 9 }, "203.0.113.60");
r = await call("GET", "/list"); const x = r.data.games.find(g => g.ip === "203.0.113.60");
assert.equal(x.port, 1024); assert.equal(x.players, 8); assert.equal(x.level, 0); assert.equal(x.diff, 2);
r = await call("POST", "/announce", "not json"); assert.equal(r.status === 400 || r.status === 200, true);
r = await call("GET", "/nothing"); assert.equal(r.status, 404);

// entries expire
const real = Date.now; Date.now = () => real() + 60000;
r = await call("GET", "/list"); assert.deepEqual(r.data.games, []);
Date.now = real;

console.log("lobby tests passed");
