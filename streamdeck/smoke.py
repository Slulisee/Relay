"""Simulated Stream Deck host and Relay HTTP receiver. Real plugin subprocess, no audio."""
import asyncio
import json
import secrets
import sys
import tempfile
import zipfile
from pathlib import Path
from urllib.parse import urlsplit, parse_qsl
from websockets.asyncio.server import serve

async def run(plugin, node):
    token = secrets.token_hex(16).upper()
    action = "io.relay.audio.control"
    state = {"armed":True, "muted":False, "voice":0,
             "pads":[{"id":"25","name":"Snare","playing":False}],
             "voices":[{"id":0,"name":"Clean"},{"id":3,"name":"Broadcast"}]}
    posts = asyncio.Queue()
    clients = set()

    async def http(reader, writer):
        try:
            request = (await reader.readuntil(b"\r\n\r\n")).decode().split("\r\n")
            method, url, _version = request[0].split()
            headers = dict((k.lower(), v.strip()) for k,v in (line.split(':',1) for line in request[1:-2]))
            if headers.get("authorization") != "Bearer " + token:
                return
            assert headers["host"] == "127.0.0.1:47632" and token not in url
            assert not headers.get("origin") and "transfer-encoding" not in headers
            assert headers.get("content-length","0") == "0"
            clients.add(headers["x-relay-client"])
            u = urlsplit(url)
            if method == "POST":
                await posts.put((u.path, dict(parse_qsl(u.query))))
                payload = {"ok":True}
            else:
                assert method == "GET" and url == "/v1/state"
                payload = state
            body = json.dumps(payload).encode()
            writer.write(("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nConnection: close\r\nContent-Length: " +
                          str(len(body)) + "\r\n\r\n").encode()+body)
            await writer.drain()
        finally:
            writer.close()
    done = asyncio.get_running_loop().create_future()
    async def host(ws):
        try:
            async def recv():
                return json.loads(await ws.recv())
            async def send(event, **payload):
                await ws.send(json.dumps(dict(context="button",device="mock",action=action,event=event,payload=payload)))
            assert await recv() == {"event":"registerPlugin","uuid":"test-plugin"}
            await send("willAppear",settings={"mode":"pad","id":"25"})
            await send("sendToPlugin",kind="pair",token=token)
            while (await recv()).get("payload",{}).get("title") != "Snare":
                pass
            await send("sendToPlugin",kind="refresh")
            while True:
                data = await recv()
                if data["event"] == "sendToPropertyInspector":
                    assert data["payload"]["pads"] == [{"id":"25","name":"Snare"}]
                    assert token not in json.dumps(data)
                    break
            await send("keyDown")
            await send("keyUp")
            path, q = await posts.get()
            assert path == "/v1/down" and q["id"] == "25"
            assert await posts.get() == ("/v1/up",{"source":q["source"]})
            for mode in ["voice","stop","mute"]:
                await send("didReceiveSettings",settings={"mode":mode,"id":"3"})
                await send("keyDown")
                await send("keyUp")
                assert await posts.get() == ("/v1/"+mode,{"id":"3"} if mode == "voice" else {})
            await send("didReceiveSettings",settings={"mode":"pad","id":"25"})
            await send("keyDown")
            path, q = await posts.get()
            assert path == "/v1/down"
            await ws.close()
            assert await posts.get() == ("/v1/up",{"source":q["source"]})
            assert len(clients) == 1
            done.set_result(None)
        except Exception as exc:
            if not done.done():
                done.set_exception(exc)
    async with await asyncio.start_server(http,"127.0.0.1",47632), serve(host,"127.0.0.1",0) as listener:
        port = listener.sockets[0].getsockname()[1]
        proc = await asyncio.create_subprocess_exec(node,str(plugin),"-port",str(port),"-pluginUUID","test-plugin",
                                                    "-registerEvent","registerPlugin","-info","{}")
        try:
            await asyncio.wait_for(done,10)
            assert await asyncio.wait_for(proc.wait(),3) == 0
        finally:
            if proc.returncode is None:
                proc.kill()
                await proc.wait()
    print("PASS packaged plugin, real WebSocket registration, authenticated HTTP, press/release, voice, stop, mute and host disconnect")

if __name__=="__main__":
    bundle=Path(__file__).resolve().parents[1]/"dist"/"Relay.streamDeckPlugin"
    with tempfile.TemporaryDirectory() as work, zipfile.ZipFile(bundle) as package:
        plugin=Path(package.extract("io.relay.audio.sdPlugin/plugin.js",work))
        asyncio.run(run(plugin,sys.argv[1] if len(sys.argv)>1 else "node"))
