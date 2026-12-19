-- Shared 5-language helper for AscNet client mods (en, ja, ko, zh-CN, zh-TW).
-- Uses XOverseaManager when available and falls back to English. The Mod List can pin the
-- mods' UI language independently of the client edition (PlayerPrefs "AscNet.ModLanguage").
local I18n = {}

local PREF_LANGUAGE = "AscNet.ModLanguage"
local LANGUAGES = {en = "English", ja = "日本語", ko = "한국어", ["zh-CN"] = "简体中文", ["zh-TW"] = "繁體中文"}
-- "auto" follows the client edition. Simplified Chinese comes first after it so a player on
-- any other client can reach it with one tap in the Mod List.
local CHOICES = {"auto", "zh-CN", "zh-TW", "en", "ja", "ko"}
local prefLoaded, prefValue = false, nil

local function playerPrefs()
    local cs = rawget(_G, "CS")
    local prefs = cs and cs.UnityEngine and cs.UnityEngine.PlayerPrefs
    if prefs then return prefs end
    return nil
end

-- nil means follow the client edition; otherwise this is one of the LANGUAGES codes.
local function Override()
    if prefLoaded then return prefValue end
    local prefs = playerPrefs()
    if not prefs then return nil end
    local ok, value = pcall(function() return prefs.GetString(PREF_LANGUAGE, "auto") end)
    if not ok then return nil end
    prefLoaded = true
    prefValue = (type(value) == "string" and LANGUAGES[value]) and value or nil
    return prefValue
end

function I18n.Language()
    local override = Override()
    if override then return override end
    local region = rawget(_G, "XOverseaManager")
    if region then
        local ok, lang = pcall(function()
            if region.IsTWRegion() then return "zh-TW" end
            if region.IsKRRegion() then return "ko" end
            if region.IsJPRegion() then return "ja" end
            if region.IsENRegion() then return "en" end
            if region.IsOverSeaRegion() then return "en" end
            return "zh-CN"
        end)
        if ok and type(lang) == "string" then
            return lang
        end
    end
    return "en"
end

-- "auto" (follow the client edition) or the pinned language code.
function I18n.LanguagePreference()
    return Override() or "auto"
end

-- Native name of a language code, for a language picker.
function I18n.LanguageName(code)
    if code == "auto" then return "Auto" end
    return LANGUAGES[code] or tostring(code or "")
end

-- Persist "auto" or a language code in PlayerPrefs so every mod loaded on later game starts
-- sees the same value. Returns false when PlayerPrefs is unavailable or the code is unknown.
function I18n.SetLanguage(code)
    if code ~= "auto" and not LANGUAGES[code] then return false end
    local prefs = playerPrefs()
    if not prefs then return false end
    local ok = pcall(function()
        prefs.SetString(PREF_LANGUAGE, code)
        prefs.Save()
    end)
    if not ok then return false end
    prefLoaded = true
    prefValue = (code ~= "auto") and code or nil
    return true
end

-- Advance to the next preference in CHOICES and return it, or nil when it could not be saved.
function I18n.CycleLanguage()
    local current = I18n.LanguagePreference()
    local index = 1
    for i, code in ipairs(CHOICES) do
        if code == current then index = i break end
    end
    local nextChoice = CHOICES[index % #CHOICES + 1]
    if not I18n.SetLanguage(nextChoice) then return nil end
    return nextChoice
end

function I18n.Pick(entry, lang)
    if type(entry) ~= "table" then
        return tostring(entry or "")
    end
    local target = lang or I18n.Language()
    return entry[target] or entry.en or ""
end

function I18n.Translator(dict, lang)
    return function(key, ...)
        local entry = dict and dict[key]
        local text = entry and I18n.Pick(entry, lang) or tostring(key or "")
        if select("#", ...) > 0 then
            local ok, formatted = pcall(string.format, text, ...)
            if ok then return formatted end
        end
        return text
    end
end

return I18n
