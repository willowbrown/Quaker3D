# Quaker 3D internet lobby

A very small service that keeps the list of open games, so players can find a game without typing an IP address.
It only lists games. The game itself is still played directly between the host and the players over UDP.

- `POST /announce`: a host says "my game is open" (the game sends this every 15 seconds; entries vanish after 50 seconds)
- `GET /list`: the games that are open right now

The host's address is taken from the connection that made the request, so nobody can list somebody else's computer.
Nothing is written to disk. Runs on the Cloudflare Workers free plan.

## Put it online

1. Make a free account at https://dash.cloudflare.com (no domain needed).
2. In this folder:

       npx wrangler login
       npx wrangler deploy

3. Wrangler prints the address, something like `https://quaker3d-lobby.YOURNAME.workers.dev`.
4. Put that address in `Assets/Scripts/QuakerLobby.cs` as `DefaultLobby`, rebuild and publish the game.
   (To try it without rebuilding, start the game with `Quaker3D.exe -lobby https://quaker3d-lobby.YOURNAME.workers.dev`.)

Until `DefaultLobby` is set, the game does not show any internet options.

## Try it on your own computer

    node test.mjs          # checks the lobby's rules
    node dev-server.mjs    # runs the lobby at http://127.0.0.1:8787
    Quaker3D.exe -host pvp -online -lobby http://127.0.0.1:8787
    Quaker3D.exe -lobby http://127.0.0.1:8787     (then Multiplayer)

## What players need

Hosting an internet game still needs **UDP port 7777 forwarded** on the host's router (or a VPN such as Tailscale).
The list does not do that for them; it only tells people where the game is.
