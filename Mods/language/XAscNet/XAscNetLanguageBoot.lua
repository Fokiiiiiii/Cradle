-- Language boot: starts both halves and adds their one menu to the main screen's second menu.
local RegionLang = require("XAscNet/XAscNetRegionLang") -- first: it starts itself here when nothing loaded it earlier
local Auto = require("XAscNet/XAscNetAutoTranslate")
local XAscNetSubMenu = require("XAscNet/XAscNetSubMenu")
local XAscNetPanel = require("XAscNet/XAscNetPanel")
local I18n = require("XAscNet/XAscNetI18n")
local U = CS.UnityEngine
local Boot = {}
local state = rawget(_G, "XAscNetLanguageBootState")
if not state then
    state = {}
    rawset(_G, "XAscNetLanguageBootState", state)
end

local TEXT = {
    title = {en = "Language", ja = "言語・翻訳", ko = "언어·번역", ["zh-CN"] = "语言与翻译", ["zh-TW"] = "語言與翻譯"},
    notice = {
        en = "With machine translation on, text on screen is sent to the service you choose (not chat, input or your name). It may charge you.",
        ja = "自動翻訳をONにすると、画面の文章を翻訳サービスに送ります（チャット・入力欄・自分の名前は除く）。料金がかかる場合があります。",
        ko = "자동 번역을 켜면 화면의 글을 선택한 번역 서비스로 보냅니다(채팅, 입력란, 내 이름 제외). 요금이 발생할 수 있습니다.",
        ["zh-CN"] = "开启自动翻译后，屏幕上的文字会发送到所选的翻译服务（聊天、输入框和你的名字除外），可能产生费用。",
        ["zh-TW"] = "開啟自動翻譯後，畫面上的文字會傳送到所選的翻譯服務（聊天、輸入欄和你的名字除外），可能產生費用。",
    },
    enabled = {en = "Machine-translate the rest", ja = "残りを自動翻訳する", ko = "나머지를 자동 번역", ["zh-CN"] = "自动翻译其余文字", ["zh-TW"] = "自動翻譯其餘文字"},
    provider = {en = "Service: %s", ja = "翻訳サービス: %s", ko = "번역 서비스: %s", ["zh-CN"] = "翻译服务：%s", ["zh-TW"] = "翻譯服務：%s"},
    ai = {en = "AI (OpenAI-compatible)", ja = "AI（OpenAI互換）", ko = "AI(OpenAI 호환)", ["zh-CN"] = "AI（兼容 OpenAI）", ["zh-TW"] = "AI（相容 OpenAI）"},
    target = {en = "Language: %s", ja = "言語: %s", ko = "언어: %s", ["zh-CN"] = "语言：%s", ["zh-TW"] = "語言：%s"},
    custom_name = {en = "Custom language", ja = "独自の言語", ko = "사용자 지정 언어", ["zh-CN"] = "自定义语言", ["zh-TW"] = "自訂語言"},
    original = {en = "Original", ja = "元のまま", ko = "원래 언어", ["zh-CN"] = "原始语言", ["zh-TW"] = "原始語言"},
    official = {en = "Official text: %s", ja = "公式の訳: %s", ko = "공식 번역: %s", ["zh-CN"] = "官方文本：%s", ["zh-TW"] = "官方文字：%s"},
    official_on = {en = "in use (%d texts, %d rows)", ja = "使用中（文言 %d、表の行 %d）", ko = "사용 중(문구 %d, 표 행 %d)", ["zh-CN"] = "使用中（文本 %d，表格行 %d）", ["zh-TW"] = "使用中（文字 %d，表格列 %d）"},
    official_restart = {en = "changes after a restart", ja = "ゲームの再起動後に切り替わります", ko = "게임을 다시 시작하면 바뀝니다", ["zh-CN"] = "重启游戏后切换", ["zh-TW"] = "重新啟動遊戲後切換"},
    official_none = {en = "not installed for this language", ja = "この言語のデータはありません", ko = "이 언어의 데이터가 없습니다", ["zh-CN"] = "没有该语言的数据", ["zh-TW"] = "沒有該語言的資料"},
    official_off = {en = "off", ja = "オフ", ko = "꺼짐", ["zh-CN"] = "关闭", ["zh-TW"] = "關閉"},
    machine = {en = "Machine translation: %s", ja = "自動翻訳: %s", ko = "자동 번역: %s", ["zh-CN"] = "自动翻译：%s", ["zh-TW"] = "自動翻譯：%s"},
    url = {en = "AI address (…/v1)", ja = "AIのURL（…/v1）", ko = "AI 주소(…/v1)", ["zh-CN"] = "AI 地址（…/v1）", ["zh-TW"] = "AI 網址（…/v1）"},
    model = {en = "AI model name", ja = "AIのモデル名", ko = "AI 모델 이름", ["zh-CN"] = "AI 模型名称", ["zh-TW"] = "AI 模型名稱"},
    googleKey = {en = "Google Cloud API key", ja = "Google CloudのAPIキー", ko = "Google Cloud API 키", ["zh-CN"] = "Google Cloud API 密钥", ["zh-TW"] = "Google Cloud API 金鑰"},
    deeplKey = {en = "DeepL API key", ja = "DeepLのAPIキー", ko = "DeepL API 키", ["zh-CN"] = "DeepL API 密钥", ["zh-TW"] = "DeepL API 金鑰"},
    key = {en = "AI API key", ja = "AIのAPIキー", ko = "AI API 키", ["zh-CN"] = "AI API 密钥", ["zh-TW"] = "AI API 金鑰"},
    google = {en = "Google Translate", ja = "Google翻訳", ko = "Google 번역", ["zh-CN"] = "Google 翻译", ["zh-TW"] = "Google 翻譯"},
    deepl = {en = "DeepL", ja = "DeepL", ko = "DeepL", ["zh-CN"] = "DeepL", ["zh-TW"] = "DeepL"},
    custom = {
        en = "Custom language: describe it (AI only)", ja = "独自の言語の説明（AIのみ）", ko = "사용자 지정 언어 설명(AI만)",
        ["zh-CN"] = "自定义语言的说明（仅 AI）", ["zh-TW"] = "自訂語言的說明（僅 AI）",
    },
    style = {
        en = "Tone or rules, e.g. pirate speech (AI only)", ja = "口調やルール 例: 関西弁で（AIのみ）", ko = "말투나 규칙, 예: 사투리로(AI만)",
        ["zh-CN"] = "语气或规则，如：文言文（仅 AI）", ["zh-TW"] = "語氣或規則，如：文言文（僅 AI）",
    },
    limit = {
        en = "Characters to send per session", ja = "1回の起動で送る文字数の上限", ko = "실행당 보낼 글자 수 한도",
        ["zh-CN"] = "每次启动发送的字符上限", ["zh-TW"] = "每次啟動傳送的字元上限",
    },
    story = {
        en = "Translate story scenes ahead", ja = "ストーリーを先に翻訳する", ko = "스토리를 미리 번역하기",
        ["zh-CN"] = "提前翻译剧情", ["zh-TW"] = "提前翻譯劇情",
    },
    font = {
        en = "Use a system font (if text shows as boxes)", ja = "端末のフォントを使う（文字が□になる時）", ko = "시스템 글꼴 사용(글자가 □로 보일 때)",
        ["zh-CN"] = "使用系统字体（文字显示为□时）", ["zh-TW"] = "使用系統字型（文字顯示為□時）",
    },
    retry = {
        en = "Restart (after an error or editing the file)", ja = "再開・ファイルを読み直す", ko = "다시 시작 / 파일 다시 읽기",
        ["zh-CN"] = "重新开始 / 重新读取文件", ["zh-TW"] = "重新開始 / 重新讀取檔案",
    },
    status = {
        en = "%s\nSaved: %d  Waiting: %d  Sent: %d / %d characters", ja = "%s\n保存済み: %d  待ち: %d  送信: %d / %d 文字",
        ko = "%s\n저장됨: %d  대기: %d  전송: %d / %d자", ["zh-CN"] = "%s\n已保存：%d  等待：%d  已发送：%d / %d 字符",
        ["zh-TW"] = "%s\n已儲存：%d  等待：%d  已傳送：%d / %d 字元",
    },
    file = {en = "Saved in: %s", ja = "保存先: %s", ko = "저장 위치: %s", ["zh-CN"] = "保存位置：%s", ["zh-TW"] = "儲存位置：%s"},
    off = {en = "Off", ja = "オフ", ko = "꺼짐", ["zh-CN"] = "已关闭", ["zh-TW"] = "已關閉"},
    running = {en = "Working", ja = "動作中", ko = "작동 중", ["zh-CN"] = "运行中", ["zh-TW"] = "執行中"},
    retrying = {en = "Error, trying again soon", ja = "エラー。少し待って再試行します", ko = "오류. 잠시 후 다시 시도합니다", ["zh-CN"] = "出错，稍后重试", ["zh-TW"] = "發生錯誤，稍後重試"},
    stopped_error = {en = "Stopped by an error", ja = "エラーで停止しました", ko = "오류로 중지됨", ["zh-CN"] = "因错误停止", ["zh-TW"] = "因錯誤停止"},
    stopped_limit = {en = "Character limit reached", ja = "文字数の上限に達しました", ko = "글자 수 한도에 도달", ["zh-CN"] = "已达到字符上限", ["zh-TW"] = "已達字元上限"},
    need_key = {en = "Enter the API key", ja = "APIキーを入力してください", ko = "API 키를 입력하세요", ["zh-CN"] = "请输入 API 密钥", ["zh-TW"] = "請輸入 API 金鑰"},
    need_url = {en = "Enter the AI address", ja = "AIのURLを入力してください", ko = "AI 주소를 입력하세요", ["zh-CN"] = "请输入 AI 地址", ["zh-TW"] = "請輸入 AI 網址"},
    need_https = {
        en = "Use https:// (http:// only for your own network)", ja = "https:// のURLにしてください（http:// は自宅などのLAN内のみ）",
        ko = "https:// 주소를 사용하세요(http://는 내 네트워크만)", ["zh-CN"] = "请使用 https://（http:// 仅限局域网）", ["zh-TW"] = "請使用 https://（http:// 僅限區域網路）",
    },
    need_model = {en = "Enter the AI model name", ja = "AIのモデル名を入力してください", ko = "AI 모델 이름을 입력하세요", ["zh-CN"] = "请输入 AI 模型名称", ["zh-TW"] = "請輸入 AI 模型名稱"},
    need_custom = {en = "Describe the custom language", ja = "独自の言語の説明を入力してください", ko = "사용자 지정 언어를 설명하세요", ["zh-CN"] = "请填写自定义语言的说明", ["zh-TW"] = "請填寫自訂語言的說明"},
    custom_ai = {en = "A custom language needs AI", ja = "独自の言語にはAIが必要です", ko = "사용자 지정 언어에는 AI가 필요합니다", ["zh-CN"] = "自定义语言需要使用 AI", ["zh-TW"] = "自訂語言需要使用 AI"},
}
local function tr(key, ...) return I18n.Translator(TEXT)(key, ...) end

local function build(panel)
    local settings = Auto.Settings()
    panel:AddText(tr("notice"), nil, 100, 21)
    local function officialText()
        local region, stats, errors = Auto.Target().region, RegionLang.Stats()
        local text
        if RegionLang.Active() ~= RegionLang.Selected() then text = tr("official_restart")
        elseif RegionLang.Active() ~= "off" then text = tr("official_on", stats.text, stats.rows)
        else text = tr(region and "official_none" or "official_off") end
        return tr("official", text) .. (errors[1] and "\n" .. errors[1] or "")
    end
    local function statusText()
        local status = Auto.Status()
        local text = officialText() .. "\n"
            .. tr("status", tr("machine", tr(status.text)), status.count, status.waiting, status.sent, status.limit)
        return status.detail ~= "" and text .. "\n" .. status.detail or text
    end
    local statusLabel = panel:AddText(statusText(), nil, 180, 21)
    local function refresh() pcall(function() statusLabel.text = statusText() end) end
    state.refresh = refresh

    local function toggle(key)
        local component = panel:AddToggle(tr(key), function(on) Auto.Change(key, on == true) refresh() end)
        component.isOn = settings[key]
    end
    -- A button that steps through the choices and shows the current one.
    local function choice(label, step)
        local component
        component = panel:AddButton(label(), function()
            step()
            component.transform:Find("TxtName"):GetComponent(typeof(U.UI.Text)).text = label()
            refresh()
        end)
    end
    local function input(key, secret)
        local component = panel:AddInput(tr(key), function(value)
            if key == "limit" then value = math.max(0, math.floor(tonumber(value) or settings.limit)) end
            Auto.Change(key, value)
            refresh()
        end, key == "limit")
        if secret then component.contentType = U.UI.InputField.ContentType.Password end
        component.text = tostring(settings[key])
    end

    choice(function()
        local target = Auto.Target()
        return tr("target", target.name ~= "Custom" and target.name or tr(target.id == "custom" and "custom_name" or "original"))
    end, function()
        for i, target in ipairs(Auto.TARGETS) do
            if target.id == settings.target then return Auto.Change("target", Auto.TARGETS[i % #Auto.TARGETS + 1].id) end
        end
    end)
    toggle("enabled")
    choice(function() return tr("provider", tr(settings.provider)) end, function()
        for i, id in ipairs(Auto.PROVIDERS) do
            if id == settings.provider then return Auto.Change("provider", Auto.PROVIDERS[i % #Auto.PROVIDERS + 1]) end
        end
    end)
    input("googleKey", true)
    input("deeplKey", true)
    input("url")
    input("model")
    input("key", true)
    input("custom")
    input("style")
    input("limit")
    toggle("story")
    toggle("font")
    panel:AddButton(tr("retry"), function() Auto.Retry() refresh() end)
    panel:AddText(tr("file", Auto.CachePath()), nil, 110, 18)
end

function Boot.Open()
    if not state.panel then
        state.panel = XAscNetPanel.New{
            name = "AscNetLanguage", title = tr("title"), tag = "[Language]", rebuild = true, edge = "left",
            init = function(panel) return build(panel) end,
        }
    end
    state.panel.Open()
end

local ok, err = pcall(XAscNetSubMenu.Add, {
    key = "language", skipId = 990005, title = tr("title"), subtitle = "AscNet",
    icon = "Assets/Product/Texture/Atlas/UiMain/UiMainIconLogoCartoon.png", open = function() Boot.Open() end,
})
if not ok then XLog.Error("Language: no second-menu entry: " .. tostring(err)) end
ok, err = pcall(Auto.Start)
if not ok then XLog.Error("Language: the translator did not start: " .. tostring(err)) end
if state.timer then XScheduleManager.UnSchedule(state.timer) end
state.timer = XScheduleManager.ScheduleForever(function()
    if state.panel and state.panel.IsOpen() and state.refresh then state.refresh() end
end, 1000, 0)
return Boot
