import unittest
import xml.etree.ElementTree as ET
from pathlib import Path

ANDROID_NS = "{http://schemas.android.com/apk/res/android}"
MANIFEST = Path(__file__).parents[1] / "launcher/app/src/main/AndroidManifest.xml"


class VpnServiceManifestTests(unittest.TestCase):
    def test_the_game_connection_cannot_be_set_as_the_always_on_vpn(self):
        # Android starts an always-on VPN's service at boot with no game named, and its lockdown blocks every app the
        # tunnel does not carry: only the game. The service declares that it does not support always-on.
        services = [service for service in ET.parse(MANIFEST).getroot().iter("service")
                    if service.get(ANDROID_NS + "name") == ".GameProxyVpnService"]
        self.assertEqual(1, len(services))
        values = {item.get(ANDROID_NS + "name"): item.get(ANDROID_NS + "value") for item in services[0].iter("meta-data")}
        self.assertEqual("false", values.get("android.net.VpnService.SUPPORTS_ALWAYS_ON"))


if __name__ == "__main__":
    unittest.main()
