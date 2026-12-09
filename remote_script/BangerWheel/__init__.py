# BangerWheel Remote Script
# Live'in icinde calisir. Banger Wheel uygulamasindan (BangerWheel.exe) gelen komutlari
# 127.0.0.1:47011 UDP portundan okur ve Live'in browser'i uzerinden uygular.
#
# Komutlar (JSON):  {"id": 1, "cmd": "ping"}
#                   {"id": 2, "cmd": "children", "path": ["audio_effects", "Reverb"]}
#                   {"id": 3, "cmd": "load",     "path": ["audio_effects", "Reverb"]}
#                   {"id": 4, "cmd": "index"}
# Cevap gonderene geri yollanir: {"id": 1, "ok": true, ...} / {"id": 1, "ok": false, "err": "..."}
import json
import os
import socket

import Live
from _Framework.ControlSurface import ControlSurface

PORT = 47011
ROOTS = ("instruments", "audio_effects", "midi_effects", "plugins", "max_for_live",
         "user_library", "sounds", "drums", "packs", "user_folders")
INDEX_ROOTS = ("instruments", "audio_effects", "midi_effects", "plugins", "max_for_live")
MAX_CHILDREN = 400   # tek UDP paketine sigsin
MAX_INDEX = 6000
APP_DIR = os.path.join(os.environ.get("LOCALAPPDATA", ""), "BangerWheel")


def _norm(name):
    name = name.strip().lower()
    for ext in (".adv", ".adg", ".vst3", ".vst", ".dll", ".amxd"):
        if name.endswith(ext):
            return name[:-len(ext)].strip()
    return name


def _find(kids, name, depth=3):
    """Ada gore ogeyi bulur: once ayni seviyede, sonra en sig alt klasorde (enine arama)."""
    want = _norm(name)
    level = kids
    for _ in range(depth + 1):
        for k in level:
            if k.name == name:
                return k
        for k in level:
            if _norm(k.name) == want:
                return k
        # Live 11.3+ efekt kategorileri ("Dynamics", "EQ & Filters"...) is_folder=False doner;
        # bu yuzden yuklenemeyen her ogeye in. Cihazlarin preset agacina inilmez (yavas olur).
        # ponytail: derinligi sinirli enine arama; agac cok buyursa index.json'dan yol cozulebilir
        level = [c for k in level if k.is_folder or not k.is_loadable for c in k.children]
        if not level:
            break
    return None


def create_instance(c_instance):
    return BangerWheel(c_instance)


class BangerWheel(ControlSurface):

    def __init__(self, c_instance):
        ControlSurface.__init__(self, c_instance)
        self._sock = None
        try:
            sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
            sock.bind(("127.0.0.1", PORT))
            sock.setblocking(False)
            self._sock = sock
            self.log_message("BangerWheel: udp %d dinleniyor" % PORT)
        except Exception as e:
            self.log_message("BangerWheel: port acilamadi: %s" % e)
        self._launch_app()

    def disconnect(self):
        if self._sock:
            self._sock.close()
            self._sock = None
        ControlSurface.disconnect(self)

    def update_display(self):
        # Live bunu ana thread'de ~100 ms'de bir cagirir; Live API'sine guvenle dokunulan yer burasi.
        ControlSurface.update_display(self)
        if not self._sock:
            return
        for _ in range(16):
            try:
                data, addr = self._sock.recvfrom(65535)
            except socket.error:
                return
            reply = {"ok": False}
            try:
                msg = json.loads(data.decode("utf-8"))
                reply["id"] = msg.get("id")
                reply.update(self._handle(msg))
                reply["ok"] = True
            except Exception as e:
                reply["err"] = "%s" % e
                self.log_message("BangerWheel: hata: %s" % e)
            try:
                self._sock.sendto(json.dumps(reply).encode("utf-8"), addr)
            except Exception as e:
                self.log_message("BangerWheel: cevap gonderilemedi: %s" % e)

    # --- komutlar ---

    def _handle(self, msg):
        cmd = msg.get("cmd")
        path = msg.get("path") or []
        if not isinstance(path, list) or not all(isinstance(p, str) for p in path):
            raise ValueError("path bir metin listesi olmali")
        app = Live.Application.get_application()
        if cmd == "ping":
            version = "%d.%d.%d" % (app.get_major_version(), app.get_minor_version(), app.get_bugfix_version())
            return {"live": version, "track": self._track()}
        if cmd == "children":
            _, kids = self._resolve(app.browser, path)
            items = [[k.name, int(k.is_loadable), int(k.is_folder or len(k.children) > 0)]
                     for k in kids[:MAX_CHILDREN]]
            return {"items": items}
        if cmd == "load":
            item, _ = self._resolve(app.browser, path)
            if item is None or not item.is_loadable:
                raise ValueError("yuklenebilir bir oge degil: " + "/".join(path))
            app.browser.load_item(item)
            self.show_message("BangerWheel: %s -> %s" % (item.name, self._track()))
            return {"track": self._track()}
        if cmd == "index":
            return {"count": self._index(app.browser)}
        raise ValueError("bilinmeyen komut: %r" % (cmd,))

    def _track(self):
        return self.song().view.selected_track.name

    def _resolve(self, browser, path):
        """path -> (item, children). user_folders koku bir liste oldugu icin item None olabilir.
        Her adim once dogrudan cocuklarda, bulunamazsa alt klasorlerde aranir (Live surumune gore
        cihazlar kategori klasorlerinde durabilir; "LowCut" ile "LowCut.adv" ayni sayilir)."""
        if not path or path[0] not in ROOTS:
            raise ValueError("bilinmeyen kok: %r" % (path[:1],))
        root = getattr(browser, path[0])
        item = None if path[0] == "user_folders" else root
        kids = list(root) if item is None else list(root.children)
        for name in path[1:]:
            item = _find(kids, name)
            if item is None:
                raise LookupError("bulunamadi: %s (burada: %s)" % (name, ", ".join(k.name for k in kids[:12])))
            kids = list(item.children)
        return item, kids

    def _index(self, browser):
        """Arama icin cihaz/plug-in listesini diske yazar (presetlere inmez)."""
        out = []

        def walk(item, path, depth):
            for child in item.children:
                if len(out) >= MAX_INDEX:
                    return
                p = path + [child.name]
                if child.is_loadable:
                    out.append(p)
                elif depth < 6:
                    walk(child, p, depth + 1)

        for root in INDEX_ROOTS:
            walk(getattr(browser, root), [root], 0)
        if not os.path.isdir(APP_DIR):
            os.makedirs(APP_DIR)
        with open(os.path.join(APP_DIR, "index.json"), "w") as f:
            json.dump({"items": out}, f)
        return len(out)

    def _launch_app(self):
        """Live acilinca tekerlek uygulamasini da baslatir (zaten aciksa uygulama kendini kapatir)."""
        exe = os.path.join(APP_DIR, "BangerWheel.exe")
        if not os.path.isfile(exe):
            self.log_message("BangerWheel: uygulama bulunamadi: " + exe)
            return
        try:
            os.startfile(exe)
        except Exception as e:
            self.log_message("BangerWheel: uygulama baslatilamadi: %s" % e)
