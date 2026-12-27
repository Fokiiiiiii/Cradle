-- Runs Mods/language against stand-ins for the client. Args: mod folder, core mod folder, client Lua folder.
local mod, core, client = arg[1], arg[2], arg[3]
table.insert(package.searchers, 2, function(name)
    for _, path in ipairs({mod .. "/" .. name .. ".lua", core .. "/" .. name .. ".lua", client .. "/" .. name:gsub("^%w+/", string.lower) .. ".lua"}) do
        local file = io.open(path, "rb")
        if file then
            local source = file:read("a"):gsub("\r", "")
            file:close()
            return assert(load(source, "@" .. path))
        end
    end
    return "\n\tno module " .. name
end)
local function same(expected, actual, what)
    if expected ~= actual then error(("%s: expected %q, got %q"):format(what, tostring(expected), tostring(actual)), 2) end
end

local time, prefs, files, requests, onScreen, constructors = 0, {}, {}, {}, {}, true
local nextId = 0
local function text(value, parents, input)
    nextId = nextId + 1
    local id, node = nextId, nil
    for _, name in ipairs(parents or {"UiMain"}) do node = {name = name, parent = node} end
    local component = {text = value, font = "game", isActiveAndEnabled = true, transform = node}
    function component:GetInstanceID() return id end
    function component:GetComponentInParent() return input and {} or nil end
    table.insert(onScreen, component)
    return component
end
local function array(list)
    local out = {Length = #list}
    for i, value in ipairs(list) do out[i - 1] = value end
    return out
end
local function newRequest(url, method, body)
    local request = {url = url, method = method, headers = {}, body = body, downloadHandler = {text = ""}}
    function request:SetRequestHeader(name, value) self.headers[name] = value end
    function request:SendWebRequest() table.insert(requests, self) return self end
    function request:Dispose() end
    return request
end
typeof = function(class) return class end
CS = {
    UnityEngine = {
        Time = {realtimeSinceStartup = 0},
        Application = {persistentDataPath = "/data"},
        UI = {Text = "Text", InputField = "InputField"},
        Object = {FindObjectsOfType = function(class) return array(class == "Text" and onScreen or {}) end, DontDestroyOnLoad = function() end},
        Font = {GetOSInstalledFontNames = function() return array({"Meiryo"}) end, CreateDynamicFontFromOSFont = function(name) return name end},
        PlayerPrefs = {GetString = function(k) return prefs[k] or "" end, SetString = function(k, v) prefs[k] = v end, Save = function() end},
        Networking = {
            UnityWebRequest = setmetatable({Put = function(url, body) return newRequest(url, "PUT", body) end},
                {__call = function(_, url, method) assert(constructors, "stripped") return newRequest(url, method) end}),
            UploadHandlerRaw = function(body) return body end,
            DownloadHandlerBuffer = function() return {text = ""} end,
        },
    },
    System = {IO = {
        Directory = {CreateDirectory = function() end},
        File = {
            Exists = function(path) return files[path] ~= nil end, ReadAllText = function(path) return files[path] end,
            AppendAllText = function(path, content) files[path] = (files[path] or "") .. content end,
        },
    }},
    XTool = {WaitNativeCoroutine = function(request, callback) request.callback = callback end},
    XRemoteConfig = {UseNativePtrReader = false},
}
-- No XScheduleManager: the client clears its timers after the MODs start, so nothing may depend on one.
local behaviour, behaviours = nil, 0
CS.XLuaBehaviour = "XLuaBehaviour"
CS.UnityEngine.GameObject = function()
    return {AddComponent = function() behaviours = behaviours + 1 behaviour = {enabled = true} return behaviour end}
end
XLog = {Error = function(message) error(message) end}
XPlayer = {Name = "Fokii"}
local BinaryTable = {ReadAllContent = function(self) return self.rows end, ReadElementInner = function(self, i) return self.rows[i] end}
package.preload["Binary/BinaryTable"] = function() return BinaryTable end
package.preload["Binary/BinaryPackItem"] = function() return {ReadAllContent = function() end, ReadSingleRow = function() end} end

-- The official half, with data for Japanese already on screen.
local official, region = {}, {active = "off", selected = "off"}
package.preload["XAscNet/XAscNetRegionLang"] = function()
    return {
        Active = function() return region.active end, IsShown = function(value) return official[value] == true end,
        Select = function(id) region.selected = id or "off" return true end,
    }
end

local Dialog = {GenDialogContent = function(self) self.shown = self.Content end}
package.preload["XMovieActions/XMovieActionDialog"] = function() return Dialog end
package.preload["XMovieActions/XMovieActionFullScreenDialogNew"] = function() return {OnEnter = function() end} end

local Json = require("XCommon/Json")
local Auto = require("XAscNet/XAscNetAutoTranslate")
local function run(ticks)
    for _ = 1, ticks or 1 do
        time = time + 0.25
        CS.UnityEngine.Time.realtimeSinceStartup = time
        behaviour.LuaLateUpdate()
    end
end
local function take()
    local request = table.remove(requests, 1)
    assert(request, "no request was sent: " .. Json.encode(Auto.Status()))
    return request, Json.decode(request.body or request.uploadHandler)
end
local function answer(request, code, body)
    request.responseCode, request.downloadHandler.text = code, body
    if code ~= 200 then request.error = "HTTP error" end
    request.callback()
end
local function answerAi(translate, wrap)
    local request, body = take()
    local out = {}
    for id, value in pairs(Json.decode(body.messages[2].content)) do out[id] = translate(value) end
    answer(request, 200, Json.encode({choices = {{message = {content = (wrap or "%s"):gsub("%%s", function() return Json.encode(out) end)}}}}))
    return request, body
end

-- Masking
local key, values = Auto.Mask("<color=#ff0000>Fokii</color> dealt 1,250.5 damage, {0} left.")
same("<color=#ff0000>{{N}}</color> dealt {{1}} damage, {0} left.", key, "mask")
same("残り{0}、Fokiiが1,250.5", Auto.Unmask("残り{0}、{{N}}が{{1}}", values), "unmask")
assert(Auto.Valid("<b>{{1}}</b> x", "<b>{{1}}</b> y") and not Auto.Valid("<b>{{1}}</b> x", "{{1}} y") and not Auto.Valid("a {{1}}", "a {{1}} {{1}}"))
local odd = "#a=b\\n\\\n<size=30>c</size>"
same(odd .. "!", Auto.Parse("\239\187\191# note\r\n" .. Auto.Line(odd, odd .. "!"))[odd], "file format")

-- Off by default, and nothing is sent until it is fully set up
Auto.Start()
Auto.Start()
same(1, behaviours, "one frame hook, however often it is started")
local confirm = text("Confirm")
run(8)
same(0, #requests, "requests while off")
Auto.Change("enabled", true)
same("off", Auto.Status().text, "no language chosen")
Auto.Change("target", "ja")
same("jp", region.selected, "one choice sets both halves")
same("need_key", Auto.Status().text, "Google is the default and needs a key")
Auto.Change("provider", "ai")
same("need_url", Auto.Status().text, "status")
run(8)
Auto.Change("url", "http://example.com/v1") Auto.Change("model", "m") Auto.Change("key", "secret")
same("need_https", Auto.Status().text, "plain http outside the own network")
for _, host in ipairs({"localhost:11434", "127.0.0.1", "192.168.1.5:80", "172.20.0.1"}) do
    Auto.Change("url", "http://" .. host .. "/v1")
    same("http://" .. host .. "/v1/chat/completions", Auto.Endpoint(), "local address")
end
for _, bad in ipairs({"http://127.0.0.1.evil.com/v1", "http://127.0.0.1@evil.com/v1", "http://1920.168.1.1.evil/v1", "ftp://x"}) do
    Auto.Change("url", bad)
    same(nil, (Auto.Endpoint()), bad)
end
same(0, #requests, "requests before setup")
Auto.Change("url", "https://ai.example/v1/")
same("running", Auto.Status().text, "status")

-- Screen text
local level5, level6 = text("Lv. 5 Fokii"), text("Lv. 6 Fokii")
local done, number, chat, typed = text("もう日本語です"), text("12:30"), text("secret chat", {"UiChatServeMain", "Grid"}), text("my input", nil, true)
local own, gone = text("Mod text", {"AscNetModList", "Row"}), text("Gone")
gone.GetInstanceID = function() error("destroyed") end
local typing = text("Hel")
run(1) typing.text = "Hello" run(1) typing.text = "Hello there" run(1)
local request, body = answerAi(function(value)
    return ({["Confirm"] = "決定", ["Lv. {{1}} {{N}}"] = "{{N}} レベル{{1}}"})[value] or error("sent " .. value)
end, "<think>{hm}</think>```json\n%s\n```")
same("https://ai.example/v1/chat/completions", request.url, "address")
same("POST", request.method, "method")
same("Bearer secret", request.headers.Authorization, "key")
assert(body.messages[1].content:find("into Japanese", 1, true))
run(6)
same("決定", confirm.text, "translated")
same("Fokii レベル5", level5.text, "number and name") same("Fokii レベル6", level6.text, "shared translation")
same("もう日本語です", done.text, "own language") same("12:30", number.text, "number")
same("secret chat", chat.text, "chat") same("my input", typed.text, "input") same("Mod text", own.text, "own menu")
request, body = take()
same('{"t1":"Hello there"}', body.messages[2].content, "only the finished text of a typewriter")
answer(request, 200, '{"choices":[{"message":{"content":"{\\"t1\\":\\"やあ\\"}"}}]}')
run(2)
same("やあ", typing.text, "typewriter")
confirm.text = "Confirm"
run(2)
same("決定", confirm.text, "set again by the game")
run(20)
same(0, #requests, "translations are not translated again")

-- Broken answers are asked for once more, then left alone
local broken = text("<b>Bold</b> move")
run(4) answerAi(function() return "タグなし" end)
run(8) answerAi(function() return "タグなし" end)
run(20)
same(0, #requests, "requests after two broken answers") same("<b>Bold</b> move", broken.text, "broken answer")

-- Remembered: a new session needs no request
local path = Auto.CachePath()
assert(files[path]:find("Confirm=決定\n", 1, true), files[path])
files[path] = files[path] .. "Confirm=OKだ\n"
Auto.Retry()
run(4)
same("OKだ", confirm.text, "edited file")
same("Fokii レベル5", level5.text, "from the file")

-- Turning it off shows the original
Auto.Change("enabled", false)
same("Confirm", confirm.text, "restored") same("Lv. 5 Fokii", level5.text, "restored")
run(5)
same("Confirm", confirm.text, "off")

-- Story scenes
requests = {} -- the broken text, asked for again after Retry
Auto.Change("enabled", true)
onScreen = {confirm}
local scene = setmetatable({FilePath = "Client/Movie/Movies/MovieX.tab", colNames = {"Id", "Type", "Params"}, rows = {
    {1, 301, {"7", "Lucia", "Hi 【kuroname】.\\nGo"}}, {2, 201, {"Assets/bg of town"}}, {3, 302, {[2] = "Choice one"}}}}, {__index = BinaryTable})
local rows = scene:ReadAllContent()
run(4)
answerAi(function(value) return (value:gsub("Hi", "やあ"):gsub("Lucia", "ルシア"):gsub("Choice one", "選択")) end)
same("やあ 【kuroname】.\\nGo", rows[1][3][3], "dialogue") same("ルシア", rows[1][3][2], "speaker")
same("選択", rows[3][3][2], "choice") same("Assets/bg of town", rows[2][3][1], "asset path")
onScreen = {text("やあ Fokii.\nGo")}
run(10)
same(0, #requests, "story text on screen is not sent again")

-- A long scene: asked for in the order it plays; the line on screen jumps the queue; a scene that copied its text before
-- the translation came shows it all the same
onScreen = {}
local long = {}
for i = 1, 60 do long[i] = {i, 301, {"", "", "line" .. string.char(96 + (i - 1) // 26 + 1, 97 + (i - 1) % 26)}} end
setmetatable({FilePath = "Client/Movie/Movies/MovieY.tab", colNames = {"Id", "Type", "Params"}, rows = long}, {__index = BinaryTable}):ReadAllContent()
local dialog = {Content = "linecb"} -- row 54, copied before any answer
onScreen = {}
run(1)
local function sentTexts(body) local out = Json.decode(body.messages[2].content) return out end
request, body = take()
same("lineaa", sentTexts(body).t1, "scene order") same("lineat", sentTexts(body).t20, "scene order")
onScreen = {text("linecb")}
run(2)
answer(request, 200, Json.encode({choices = {{message = {content = "{}"}}}}))
run(3)
request, body = take()
same("linecb", sentTexts(body).t1, "the line on screen goes first")
local answers = {}
for id, value in pairs(sentTexts(body)) do answers[id] = "訳" .. value end
answer(request, 200, Json.encode({choices = {{message = {content = Json.encode(answers)}}}}))
Dialog.GenDialogContent(dialog)
same("訳linecb", dialog.shown, "translated when the line is shown") same("linecb", dialog.Content, "the scene's own copy")
onScreen, requests = {}, {}
Auto.Retry() requests = {}

-- A dialect of the same language has its own file, and changing it drops the request in flight
onScreen = {text("今日は寒い")}
run(4) same(0, #requests, "Japanese into Japanese")
Auto.Change("style", "関西弁 100%")
assert(Auto.CachePath() ~= path)
run(4)
local late, sent = take()
assert(sent.messages[1].content:find("関西弁 100%", 1, true))
Auto.Change("style", "")
answer(late, 200, '{"choices":[{"message":{"content":"{\\"t1\\":\\"寒いわ\\"}"}}]}')
run(4) same("今日は寒い", onScreen[1].text, "late answer")

-- Official wording is left alone, unless a style is wanted or it is another language's
region.active, official = "jp", {["決定"] = true, ["勝利\\n条件"] = true}
Auto.Retry()
onScreen = {text("決定"), text("勝利\n条件")}
run(6) same(0, #requests, "official text")
region.active = "cn"
Auto.Retry()
run(6) same(1, #requests, "another language's official text")
region.active, requests = "jp", {}
Auto.Change("style", "関西弁")
run(6) same(1, #requests, "official text in a style")
Auto.Change("style", "")
region.active, official, requests = "off", {}, {}

-- DeepL
Auto.Change("provider", "deepl") Auto.Change("deeplKey", "abc:fx")
onScreen = {text("Use <color=red>A & B</color> 3 times")}
run(4)
request, body = take()
same("https://api-free.deepl.com/v2/translate", request.url, "DeepL address")
same("DeepL-Auth-Key abc:fx", request.headers.Authorization, "DeepL key")
same('Use <x id="1"/>A &amp; B<x id="2"/> <x id="3"/> times', body.text[1], "DeepL text") same("JA", body.target_lang, "DeepL language")
answer(request, 200, Json.encode({translations = {{text = '<x id="1"/>A &amp; B<x id="2"></x>を<x id="3" />回使う'}}}))
run(2)
same("<color=red>A & B</color>を3回使う", onScreen[1].text, "DeepL")

-- Google: plain text when nothing needs protecting, HTML otherwise; each service gets only its own key
Auto.Change("provider", "google") Auto.Change("googleKey", "gkey")
onScreen = {text("Fish & chips\nnow")}
run(4)
request, body = take()
same("https://translation.googleapis.com/language/translate/v2", request.url, "Google address")
same("gkey", request.headers["X-goog-api-key"], "Google key") same(nil, request.headers.Authorization, "other keys")
same("text", body.format, "format") same("Fish & chips\nnow", body.q[1], "plain text") same("ja", body.target, "Google language")
answer(request, 200, '{"data":{"translations":[{"translatedText":"魚 & 芋\\n今"}]}}')
run(2) same("魚 & 芋\n今", onScreen[1].text, "Google text")
onScreen = {text("Win <b>5</b> & go\nnow"), text("Plain <3")}
local before = Auto.Status().sent
run(4)
request, body = take()
same("html", body.format, "format")
same('Win <span translate="no" id="1">1</span><span translate="no" id="2">2</span><span translate="no" id="3">3</span> &amp; go<br>now', body.q[1], "HTML")
same("Plain &lt;" .. '<span translate="no" id="1">1</span>', body.q[2], "HTML")
same(before + utf8.len(body.q[1]) + utf8.len(body.q[2]), Auto.Status().sent, "markup is counted")
answer(request, 200, Json.encode({data = {translations = {
    {translatedText = '今 <br> <span id="1" translate="no">1</span><span translate="no" id="2">2</span><span translate="no" id="3">3</span>勝&#39;&amp;'},
    {translatedText = 'ただの&lt;<span translate="no" id="1">1</span>'}}}}))
run(2)
same("今\n<b>5</b>勝'&", onScreen[1].text, "Google HTML") same("ただの<3", onScreen[2].text, "Google HTML")

-- The five languages, with every service
local samples = {ja = "決定する", en = "Confirm it", ko = "확인", ["zh-CN"] = "确认开始", ["zh-TW"] = "確認開始"}
local regions = {ja = "jp", en = "en", ko = "kr", ["zh-CN"] = "cn", ["zh-TW"] = "tw"}
local deeplCodes = {ja = "JA", en = "EN-US", ko = "KO", ["zh-CN"] = "ZH-HANS", ["zh-TW"] = "ZH-HANT"}
local prompts = {ja = "Japanese", en = "English", ko = "Korean", ["zh-CN"] = "Simplified Chinese", ["zh-TW"] = "Traditional Chinese"}
Auto.Change("url", "https://ai.example/v1") Auto.Change("model", "m")
for id, sample in pairs(samples) do
    Auto.Change("target", id)
    same(regions[id], region.selected, id .. " region")
    for _, provider in ipairs(Auto.PROVIDERS) do
        Auto.Change("provider", provider)
        files[Auto.CachePath()] = nil
        Auto.Retry()
        local source = id == "en" and "はじめる" or "Start it"
        onScreen = {text(source)}
        run(4)
        request, body = take()
        if provider == "google" then
            same(id, body.target, "Google code")
            answer(request, 200, Json.encode({data = {translations = {{translatedText = sample}}}}))
        elseif provider == "deepl" then
            same(deeplCodes[id], body.target_lang, "DeepL code")
            answer(request, 200, Json.encode({translations = {{text = sample}}}))
        else
            assert(body.messages[1].content:find("into " .. prompts[id], 1, true), id)
            answer(request, 200, Json.encode({choices = {{message = {content = Json.encode({t1 = sample})}}}}))
        end
        run(12)
        same(sample, onScreen[1].text, id .. " with " .. provider)
        same(0, #requests, id .. " result is not sent again")
    end
end
Auto.Change("target", "ja") Auto.Change("provider", "deepl")

-- Errors: wait and try again, stop on a wrong key, stop at the limit, survive a lost answer
onScreen = {text("Network test")}
run(4) answer((take()), 503, "busy")
run(4) same(0, #requests, "waits") same("retrying", Auto.Status().text, "status")
run(20) answer((take()), 403, "denied")
run(200) same(0, #requests, "stopped") same("stopped_error", Auto.Status().text, "status")
assert(Auto.Status().detail:find("HTTP 403 denied", 1, true) and not Auto.Status().detail:find("abc:fx", 1, true))
constructors = false
Auto.Retry()
run(4)
take() run(4 * 125 + 24)
request = take()
same("POST", request.method, "fallback method") assert(request.body, "fallback body")
answer(request, 200, '{"translations":[{"text":"通信テスト"}]}')
run(2) same("通信テスト", onScreen[1].text, "after a lost answer")
Auto.Change("limit", 5)
onScreen = {text("Too long for the limit")}
Auto.Retry() run(8)
same(0, #requests, "limit") same("stopped_limit", Auto.Status().text, "status")

-- System font
Auto.Change("limit", 1000) Auto.Change("font", true)
onScreen = {text("Network test")}
run(2)
same("Meiryo", onScreen[1].font, "font")
Auto.Change("enabled", false)
same("game", onScreen[1].font, "font restored")
same(true, Json.decode(prefs.AscNetAutoTranslate).font, "settings saved")

-- Settings saved before Google was the default
local current = rawget(_G, "XAscNetAutoTranslateState")
local function loaded(saved) prefs.AscNetAutoTranslate, current.settings = saved, nil return Auto.Settings() end
same("google", loaded('{"provider":"ai","url":"","model":"","key":""}').provider, "never set up")
same("ai", loaded('{"provider":"ai","url":"https://a/v1","model":"m","key":"k"}').provider, "AI in use")
local deepl = loaded('{"provider":"deepl","url":"","model":"","key":"d:fx"}')
same("deepl", deepl.provider, "DeepL in use") same("d:fx", deepl.deeplKey, "DeepL key") same("", deepl.key, "moved key")
same("ai", loaded('{"provider":"ai","googleKey":""}').provider, "chosen since")
print("ok")
