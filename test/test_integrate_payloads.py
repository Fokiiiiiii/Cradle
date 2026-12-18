import os
import pathlib
import subprocess
import sys
import tempfile
import unittest

SCRIPT = pathlib.Path(__file__).resolve().parents[1] / 'server' / 'integrate_payloads.py'
SESSION = pathlib.Path(os.environ.get('CRADLE_SOURCE', '../Cradle')) / 'AscNet.GameServer' / 'Session.cs'

class PayloadIntegrationTest(unittest.TestCase):
    def test_anchors_and_repeated_integration(self):
        if not SESSION.is_file():
            self.skipTest("CRADLE_SOURCE does not contain Session.cs")
        with tempfile.TemporaryDirectory() as directory:
            path = pathlib.Path(directory) / 'Session.cs'
            source = SESSION.read_text(encoding="utf-8-sig")
            anchor = '                                    string safeName = IsSafeRpcIdentifier(dispatchRequestName) ? dispatchRequestName! : "<invalid>";'
            hook = '                                    SentryDispatchHook.Capture?.Invoke(ex, IsSafeRpcIdentifier(dispatchRequestName) && PacketFactory.GetRequestPacketHandler(dispatchRequestName!) is not null ? dispatchRequestName! : "<unknown>", dispatchRequestId, packet.EffectiveContentLength);'
            self.assertEqual(1, source.count(anchor))
            path.write_text(source.replace(anchor, anchor + "\n" + hook))
            result = subprocess.run([sys.executable, str(SCRIPT), str(path)], capture_output=True)
            self.assertEqual(0, result.returncode, result.stderr)
            transformed = path.read_text()
            self.assertIn('SentryDispatchHook.Begin(this, request.Id', transformed)
            self.assertIn('SentryDispatchHook.End(this);', transformed)
            self.assertIn('SentryDispatchHook.CaptureForSession(this, ex,', transformed)
            self.assertEqual(1, transformed.count('SentryDispatchHook.Response(this, clientSeq'))
            self.assertEqual(1, transformed.count('SentryDispatchHook.ResponseEnvelope(this, clientSeq'))
            self.assertNotIn('SentryDispatchHook.Response(this, clientSeq, MessagePackSerializer.Serialize(response))', transformed)
            second = subprocess.run([sys.executable, str(SCRIPT), str(path)], capture_output=True)
            self.assertNotEqual(0, second.returncode)
            self.assertEqual(transformed, path.read_text())

if __name__ == '__main__':
    unittest.main()
