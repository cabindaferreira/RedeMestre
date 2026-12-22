"""Simulates the command line of a Cisco switch over SSH (user admin, password Ensaio#2026) for the UI test."""
import re
import socket
import sys
import threading
import time

import paramiko

KEY = paramiko.RSAKey.generate(2048)
CONFIG = ["hostname SW-ENSAIO", "ip default-gateway 192.168.1.1", "end"]
ANSWERS = {
    "show version": "Cisco IOS Software, C2960X Software (C2960X-UNIVERSALK9-M), Version 15.2(7)E8, RELEASE SOFTWARE",
    "show ip interface brief": "Interface              IP-Address      OK? Method Status                Protocol\n"
                               "Vlan1                  192.168.1.2     YES NVRAM  up                    up\n"
                               "GigabitEthernet0/1     unassigned      YES unset  up                    up\n"
                               "GigabitEthernet0/7     unassigned      YES unset  down                  down",
    "show interfaces status err-disabled": "Port      Name               Status       Reason               Err-disabled Vlans\n"
                                           "Gi0/7                        err-disabled bpduguard",
    "show interfaces": "GigabitEthernet0/1 is up, line protocol is up (connected)\n  Full-duplex, 1000Mb/s\n"
                       "     5210 input errors, 5200 CRC, 0 frame",
    "show processes cpu | include CPU": "CPU utilization for five seconds: 7%/0%; one minute: 8%; five minutes: 8%",
    "show logging": "%IP-4-DUPADDR: Duplicate address 192.168.1.2 on Vlan1, sourced by 0011.2233.4455",
    "show running-config": "\n".join(CONFIG),
    "show running-config | include ip default-gateway|ip routing": "ip default-gateway 192.168.1.1",
}


class Server(paramiko.ServerInterface):
    def check_auth_password(self, username, password):
        ok = (username, password) == ("admin", "Ensaio#2026")
        return paramiko.AUTH_SUCCESSFUL if ok else paramiko.AUTH_FAILED

    def get_allowed_auths(self, username):
        return "password"

    def check_channel_request(self, kind, chanid):
        return paramiko.OPEN_SUCCEEDED

    def check_channel_pty_request(self, *args):
        return True

    def check_channel_shell_request(self, channel):
        threading.Thread(target=shell, args=(channel,), daemon=True).start()
        return True


def shell(channel):
    mode = ""
    send = lambda text: channel.sendall(text.replace("\n", "\r\n"))
    send("\nSW-ENSAIO#")
    buffer = ""
    while data := channel.recv(1024):
        buffer += data.decode()
        while "\r" in buffer:
            command, buffer = buffer.split("\r", 1)
            print(command, flush=True)
            send(command + "\n")
            if command == "configure terminal":
                mode = "(config)"
            elif command == "end":
                mode = ""
            elif command.startswith("interface "):
                mode = "(config-if)"
            elif command in ANSWERS:
                # In small pieces like a real device
                for piece in re.findall(r"(?s).{1,60}", ANSWERS[command]):
                    send(piece)
                    time.sleep(0.01)
                send("\n")
            send(f"SW-ENSAIO{mode}#")


listener = socket.create_server(("127.0.0.1", int(sys.argv[1])))
while True:
    client, _ = listener.accept()
    transport = paramiko.Transport(client)
    transport.local_version = "SSH-2.0-Cisco-1.25"
    transport.add_server_key(KEY)
    transport.start_server(server=Server())
