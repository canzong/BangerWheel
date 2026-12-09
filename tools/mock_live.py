"""Remote Script'i Live olmadan dener: sahte bir Live API'si kurar, gercek __init__.py'yi yukler.

    python mock_live.py            komutlari gonderip cevaplari dogrular (hata varsa assert patlar)
    python mock_live.py serve 30   30 saniye boyunca sahte Live gibi 47011 portunu dinler (uygulamayi denemek icin)
"""
import importlib.util
import json
import os
import socket
import sys
import tempfile
import time
import types


class Item:
    def __init__(self, name, loadable, kids):
        self.name, self.is_loadable, self.children = name, loadable, list(kids)
        self.is_folder = not loadable and name != "Dynamics"   # Live 11.3 kategorileri is_folder=False
        self.is_device = loadable


def dev(name, *kids):
    return Item(name, True, kids)


def folder(name, *kids):
    return Item(name, False, kids)


class Browser:
    audio_effects = folder(
        "Audio Effects",
        dev("EQ Eight", folder("Mastering", dev("Air Lift"), dev("LowCut.adv")), dev("Default EQ")),
        dev("Compressor", dev("Brick Wall"), dev("Gentle Squeeze")),
        dev("Reverb"), dev("Delay"), dev("Saturator"), dev("Utility"),
        folder("Dynamics", dev("Glue Compressor")))   # Live 12 gibi kategori klasoru
    instruments = folder("Instruments", dev("Wavetable"), dev("Operator", folder("Bass", dev("Sub Bass"))))
    midi_effects = folder("MIDI Effects", dev("Arpeggiator"))
    plugins = folder("Plug-Ins", folder("VST3", folder("FabFilter", dev("Pro-Q 3"))))
    max_for_live = sounds = drums = packs = user_library = folder("empty")
    user_folders = []
    loaded = []

    def load_item(self, item):
        self.loaded.append(item.name)
        print("LOAD", item.name)


class App:
    browser = Browser()
    get_major_version = staticmethod(lambda: 11)
    get_minor_version = staticmethod(lambda: 3)
    get_bugfix_version = staticmethod(lambda: 12)


class ControlSurface:
    def __init__(self, c_instance):
        pass

    def disconnect(self):
        pass

    def update_display(self):
        pass

    def log_message(self, text):
        print("LOG", text)

    def show_message(self, text):
        print("MSG", text)

    def song(self):
        track = types.SimpleNamespace(name="3-Bass")
        return types.SimpleNamespace(view=types.SimpleNamespace(selected_track=track))


def load_script():
    live = types.ModuleType("Live")
    live.Application = types.SimpleNamespace(get_application=lambda: App)
    framework = types.ModuleType("_Framework")
    cs = types.ModuleType("_Framework.ControlSurface")
    cs.ControlSurface = ControlSurface
    sys.modules.update({"Live": live, "_Framework": framework, "_Framework.ControlSurface": cs})
    here = os.path.dirname(os.path.abspath(__file__))
    path = os.path.join(here, "..", "remote_script", "BangerWheel", "__init__.py")
    spec = importlib.util.spec_from_file_location("bangerwheel_script", path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    module.APP_DIR = tempfile.mkdtemp()   # gercek index.json'u ezme, gercek uygulamayi baslatma
    return module, module.create_instance(None)


def check():
    module, script = load_script()
    client = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    client.settimeout(2)

    def ask(cmd, *path):
        client.sendto(json.dumps({"id": 7, "cmd": cmd, "path": list(path)}).encode(), ("127.0.0.1", module.PORT))
        time.sleep(0.05)
        script.update_display()
        reply = json.loads(client.recvfrom(65535)[0])
        assert reply["id"] == 7, reply
        return reply

    assert ask("ping") == {"id": 7, "ok": True, "live": "11.3.12", "track": "3-Bass"}
    kids = ask("children", "audio_effects")
    assert kids["ok"] and kids["items"][0] == ["EQ Eight", 1, 1] and kids["items"][2] == ["Reverb", 1, 0], kids
    assert ask("children", "audio_effects", "EQ Eight")["items"] == [["Mastering", 0, 1], ["Default EQ", 1, 0]]
    assert ask("load", "audio_effects", "EQ Eight", "Mastering", "Air Lift")["ok"] and Browser.loaded == ["Air Lift"]
    assert not ask("load", "audio_effects", "EQ Eight", "Mastering")["ok"]      # klasor yuklenmez
    assert not ask("load", "audio_effects", "Yok Boyle Bir Sey")["ok"]
    assert not ask("children", "__class__")["ok"]                                # kok listesi disina cikilamaz
    assert not ask("nope")["ok"]
    # kategori klasorundeki cihaz, uzantisiz preset adi, alt klasordeki plug-in
    assert ask("load", "audio_effects", "Glue Compressor")["ok"] and Browser.loaded[-1] == "Glue Compressor"
    assert ask("load", "audio_effects", "EQ Eight", "lowcut")["ok"] and Browser.loaded[-1] == "LowCut.adv"
    assert ask("load", "plugins", "Pro-Q 3")["ok"] and Browser.loaded[-1] == "Pro-Q 3"
    assert ask("index")["count"] == 11   # 2 enstruman + 7 efekt + 1 MIDI + 1 plug-in
    with open(os.path.join(module.APP_DIR, "index.json")) as f:
        assert ["plugins", "VST3", "FabFilter", "Pro-Q 3"] in json.load(f)["items"]
    script.disconnect()
    print("OK: remote script testleri gecti")


def serve(seconds):
    _, script = load_script()
    end = time.time() + seconds
    while time.time() < end:
        script.update_display()
        time.sleep(0.1)
    script.disconnect()


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "serve":
        serve(float(sys.argv[2]) if len(sys.argv) > 2 else 30)
    else:
        check()
