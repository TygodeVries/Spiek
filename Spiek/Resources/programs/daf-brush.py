#!/usr/bin/env python3
"""LAN relay server for DAF Brush multiplayer (MultiplayerType.Lan).

Runs entirely offline on any PC/laptop on the same network as the headsets.
Python 3.8+ standard library only, no install needed:

    python3 lan_relay.py              # TCP 7777, discovery on UDP 7778
    python3 lan_relay.py --port 9000

The relay knows nothing about drawing: it keeps rooms, tells clients who joined
or left, and forwards message bytes to everyone else in the room or to one player.

Frame format (both directions): int32 little-endian length, then body.
Body starts with a message type byte, see LanProtocol in LanTransport.cs.
"""

import argparse
import asyncio
import socket
import struct
import time

JOIN, LEAVE, MSG = 2, 3, 4
WELCOME, ROOMS, JOINED, JOIN_FAILED, PLAYER_JOINED, PLAYER_LEFT, MSG_FROM = 10, 11, 12, 13, 14, 15, 16

DISCOVER_REQUEST = b"DAFBRUSH_DISCOVER"
MAX_FRAME = 256 * 1024 * 1024
START = time.monotonic()


def now_ms():
    return int((time.monotonic() - START) * 1000)


def pack_str(s):
    b = s.encode("utf-8")
    return struct.pack("<H", len(b)) + b


class Client:
    def __init__(self, cid, writer):
        self.id = cid
        self.writer = writer
        self.room = None
        self.msgs_sent = 0
        self.msgs_recv = 0
        self.bytes_recv = 0

    def send(self, body):
        if not self.writer.is_closing():
            self.writer.write(struct.pack("<i", len(body)) + body)
            self.msgs_sent += 1


class Relay:
    def __init__(self):
        self.next_id = 1
        self.clients = {}
        self.rooms = {}

    def log(self, *args):
        print(time.strftime("%H:%M:%S"), *args, flush=True)

    def rooms_body(self):
        body = bytes([ROOMS]) + struct.pack("<i", len(self.rooms))
        for name, room in self.rooms.items():
            body += pack_str(name) + struct.pack("<ii", len(room["members"]), room["max"])
        return body

    def broadcast_rooms(self):
        body = self.rooms_body()
        self.log(f"broadcasting room list ({len(self.rooms)} rooms) to {len(self.clients)} clients")
        for c in self.clients.values():
            c.send(body)

    def leave_room(self, c):
        if c.room is None:
            return
        room = self.rooms.get(c.room)
        name, c.room = c.room, None
        if room is None:
            return
        if c.id in room["members"]:
            room["members"].remove(c.id)
        for mid in room["members"]:
            self.clients[mid].send(bytes([PLAYER_LEFT]) + struct.pack("<i", c.id))
        if not room["members"]:
            del self.rooms[name]
            self.log(f"player {c.id} left room '{name}' (room closed; {len(self.rooms)} active rooms)")
        else:
            self.log(f"player {c.id} left room '{name}' ({len(room['members'])} players remaining)")
        self.broadcast_rooms()

    def join_room(self, c, name, max_players):
        self.leave_room(c)
        existed = name in self.rooms
        room = self.rooms.setdefault(name, {"max": max_players, "members": []})
        if room["max"] > 0 and len(room["members"]) >= room["max"]:
            self.log(f"player {c.id} failed to join room '{name}' ({len(room['members'])}/{room['max']} full)")
            c.send(bytes([JOIN_FAILED]) + pack_str("Room is full"))
            if not existed:
                del self.rooms[name]
            return
        existing = list(room["members"])
        room["members"].append(c.id)
        c.room = name
        c.send(bytes([JOINED]) + struct.pack("<i", len(existing)) +
               b"".join(struct.pack("<i", i) for i in existing))
        for mid in existing:
            self.clients[mid].send(bytes([PLAYER_JOINED]) + struct.pack("<i", c.id))
        max_label = room["max"] if room["max"] > 0 else "unlimited"
        action = "created and joined" if not existed else "joined"
        self.log(f"player {c.id} {action} room '{name}' ({len(room['members'])}/{max_label} players; existing={existing})")
        self.broadcast_rooms()

    def forward(self, c, target, payload):
        if c.room is None:
            self.log(f"player {c.id} sent msg ({len(payload)}B, target={target}) while not in a room; dropped")
            return
        room = self.rooms[c.room]
        body = bytes([MSG_FROM]) + struct.pack("<i", c.id) + payload
        if target == 0:
            recipients = [mid for mid in room["members"] if mid != c.id]
            for mid in recipients:
                self.clients[mid].send(body)
            self.log(f"player {c.id} broadcast {len(payload)}B in room '{c.room}' to {len(recipients)} players")
        elif target in room["members"]:
            self.clients[target].send(body)
            self.log(f"player {c.id} sent {len(payload)}B in room '{c.room}' to player {target}")
        else:
            self.log(f"player {c.id} sent {len(payload)}B in room '{c.room}' to unknown target {target}; dropped")

    async def handle(self, reader, writer):
        c = Client(self.next_id, writer)
        self.next_id += 1
        self.clients[c.id] = c
        addr = writer.get_extra_info("peername")
        self.log(f"player {c.id} connected from {addr} (total clients={len(self.clients)})")
        c.send(bytes([WELCOME]) + struct.pack("<iq", c.id, now_ms()))
        c.send(self.rooms_body())
        try:
            while True:
                (length,) = struct.unpack("<i", await reader.readexactly(4))
                if length <= 0 or length > MAX_FRAME:
                    raise ValueError(f"bad frame length {length}")
                body = await reader.readexactly(length)
                c.msgs_recv += 1
                c.bytes_recv += 4 + length
                kind = body[0]
                if kind == JOIN:
                    (n,) = struct.unpack_from("<H", body, 1)
                    name = body[3:3 + n].decode("utf-8")
                    (max_players,) = struct.unpack_from("<i", body, 3 + n)
                    self.log(f"player {c.id} requested JOIN room='{name}' max={max_players}")
                    self.join_room(c, name, max_players)
                elif kind == LEAVE:
                    self.log(f"player {c.id} requested LEAVE")
                    self.leave_room(c)
                elif kind == MSG:
                    (target,) = struct.unpack_from("<i", body, 1)
                    self.forward(c, target, body[5:])
                else:
                    self.log(f"player {c.id} sent unknown message type {kind} ({length}B)")
                await writer.drain()
        except (asyncio.IncompleteReadError, ConnectionError, ValueError, struct.error) as e:
            if not isinstance(e, asyncio.IncompleteReadError):
                self.log(f"player {c.id} error: {e}")
            else:
                self.log(f"player {c.id} stream closed ({e.partial} bytes in partial read)")
        finally:
            self.leave_room(c)
            del self.clients[c.id]
            writer.close()
            self.log(
                f"player {c.id} disconnected (recv={c.msgs_recv} msgs/{c.bytes_recv}B, "
                f"sent={c.msgs_sent} msgs, remaining clients={len(self.clients)})"
            )


class Discovery(asyncio.DatagramProtocol):
    def __init__(self, relay, tcp_port):
        self.relay = relay
        self.reply = f"DAFBRUSH_SERVER:{tcp_port}".encode()
        self.queries = 0

    def connection_made(self, transport):
        self.transport = transport
        self.relay.log("UDP discovery listener ready")

    def datagram_received(self, data, addr):
        self.queries += 1
        if data.strip() == DISCOVER_REQUEST:
            self.relay.log(f"discovery request #{self.queries} from {addr[0]}:{addr[1]} -> replied {self.reply.decode()}")
            self.transport.sendto(self.reply, addr)
        else:
            self.relay.log(f"ignored UDP packet ({len(data)}B) from {addr[0]}:{addr[1]}")


def local_ips():
    ips = set()
    try:
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as s:
            s.connect(("10.255.255.255", 1))
            ips.add(s.getsockname()[0])
    except OSError:
        pass
    try:
        for info in socket.getaddrinfo(socket.gethostname(), None, socket.AF_INET):
            ips.add(info[4][0])
    except socket.gaierror:
        pass
    return sorted(ip for ip in ips if not ip.startswith("127."))


async def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--port", type=int, default=7777, help="TCP port for clients (default 7777)")
    ap.add_argument("--discovery-port", type=int, default=7778, help="UDP port for auto-discovery (default 7778)")
    args = ap.parse_args()

    relay = Relay()
    relay.log(f"starting TCP server on 0.0.0.0:{args.port}")
    server = await asyncio.start_server(relay.handle, "0.0.0.0", args.port)
    relay.log(f"starting UDP discovery listener on 0.0.0.0:{args.discovery_port}")
    loop = asyncio.get_running_loop()
    await loop.create_datagram_endpoint(lambda: Discovery(relay, args.port),
                                        local_addr=("0.0.0.0", args.discovery_port),
                                        allow_broadcast=True)
    relay.log(f"DAF Brush LAN relay on TCP {args.port}, discovery on UDP {args.discovery_port}")
    relay.log("this machine's addresses: " + (", ".join(local_ips()) or "unknown"))
    async with server:
        await server.serve_forever()


if __name__ == "__main__":
    try:
        asyncio.run(main())
    except KeyboardInterrupt:
        print(time.strftime("%H:%M:%S"), "shutting down relay", flush=True)