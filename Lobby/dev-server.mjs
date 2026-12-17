// Runs the lobby on your own computer for testing:  node dev-server.mjs [port]
// (the real thing runs on Cloudflare; see README.md)
import http from "node:http";
import { Lobby } from "./worker.js";

const lobby = new Lobby({}, {});
const port = Number(process.argv[2] || 8787);
http.createServer(async (req, res) => {
  let body = "";
  for await (const c of req) body += c;
  const headers = new Headers({ "CF-Connecting-IP": req.socket.remoteAddress.replace("::ffff:", "") });
  const r = new Request("http://lobby" + req.url, { method: req.method, headers, body: req.method === "POST" ? body : undefined });
  const out = await lobby.fetch(r);
  res.writeHead(out.status, { "content-type": "application/json" });
  res.end(await out.text());
}).listen(port, "127.0.0.1", () => console.log("lobby on http://127.0.0.1:" + port));
