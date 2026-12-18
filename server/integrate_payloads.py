import sys
from pathlib import Path

path = Path(sys.argv[1] if len(sys.argv) > 1 else "AscNet.GameServer/Session.cs")
text = path.read_text(encoding="utf-8-sig")
changes = [
    ('                                            activeDispatchResponseSent = false;\n                                            try', '                                            activeDispatchResponseSent = false;\n                                            SentryDispatchHook.Begin(this, request.Id, PacketFactory.GetRequestPacketHandler(requestName) is null ? "<unknown>" : requestName, request.Content, IsAuthenticated);\n                                            try'),
    ('                                                activeClientRequest = null;\n                                                activeDispatchRequestId = null;', '                                                SentryDispatchHook.End(this);\n                                                activeClientRequest = null;\n                                                activeDispatchRequestId = null;'),
    ('                (envBuf, envLen) = PacketCodec.SerializeResponseEnvelopePooled(clientSeq, name, response, out payloadLen);\n            }\n            SendResponsePacket(new Packet()', '                (envBuf, envLen) = PacketCodec.SerializeResponseEnvelopePooled(clientSeq, name, response, out payloadLen);\n            }\n            if (activeDispatchRequestId == clientSeq && SentryDispatchHook.IsActive(this, clientSeq)) SentryDispatchHook.ResponseEnvelope(this, clientSeq, envBuf, envLen, payloadLen);\n            SendResponsePacket(new Packet()'),
    ('        {\n            if (BigWorldPacketDumpEnvEnabled && ShouldDumpBigWorldPacket(name))\n                ProbeBigWorldPacket("response", name, responseContent, clientSeq, 0);', '        {\n            if (activeDispatchRequestId == clientSeq && SentryDispatchHook.IsActive(this, clientSeq)) SentryDispatchHook.Response(this, clientSeq, responseContent);\n            if (BigWorldPacketDumpEnvEnabled && ShouldDumpBigWorldPacket(name))\n                ProbeBigWorldPacket("response", name, responseContent, clientSeq, 0);'),
    ('                                    SentryDispatchHook.Capture?.Invoke(ex, IsSafeRpcIdentifier(dispatchRequestName) && PacketFactory.GetRequestPacketHandler(dispatchRequestName!) is not null ? dispatchRequestName! : "<unknown>", dispatchRequestId, packet.EffectiveContentLength);', '                                    SentryDispatchHook.CaptureForSession(this, ex, IsSafeRpcIdentifier(dispatchRequestName) && PacketFactory.GetRequestPacketHandler(dispatchRequestName!) is not null ? dispatchRequestName! : "<unknown>", dispatchRequestId, packet.EffectiveContentLength);'),
]
for old, new in changes:
    if text.count(old) != 1:
        raise SystemExit("sentry payload anchor mismatch")
    text = text.replace(old, new, 1)
path.write_text(text, encoding="utf-8")
