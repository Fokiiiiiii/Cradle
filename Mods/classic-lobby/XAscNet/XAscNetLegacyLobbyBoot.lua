local manager = XLuaUiManager
if type(manager) ~= "table" or type(manager.New) ~= "function" or type(manager.Register) ~= "function" then
    return
end

local hookKey = "AscNetLegacyLobby"
if rawget(manager, hookKey) then return end

local state = { original = manager.New }
manager[hookKey] = state

local legacyPath = "XUi/XUiMain/Legacy/XUiMain"
local panelPath = "XUi/XUiSceneSettingMain/XScenePanelSkin"
local preference = "AscNet.ClassicLobby"
local entry = -490001
local panelNames = {
    "PanelRightTop", "PanelRightMid", "PanelRightBottom",
    "PanelLeftTop", "PanelLeftBottom", "PanelOther",
    "PanelRightMidSecond", "PanelLeftCalendar", "PanelVideo",
}

local function isJapanese()
    return XOverseaManager and XOverseaManager.IsJPRegion and XOverseaManager.IsJPRegion()
end

local function enabled()
    return CS.UnityEngine.PlayerPrefs.GetInt(preference, 0) == 1
end

local function setEnabled(value)
    CS.UnityEngine.PlayerPrefs.SetInt(preference, value and 1 or 0)
    CS.UnityEngine.PlayerPrefs.Save()
end

local function note(message)
    if XLog and XLog.Debug then XLog.Debug("[Classic lobby] " .. message) end
end

local function hasLegacyPanels(proxy)
    for _, name in ipairs(panelNames) do
        local found = proxy:FindGameObject(name)
        if not found or XTool.UObjIsNil(found) then return false end
    end
    return true
end

local function getLegacyClass()
    if state.class then return state.class end
    if state.checked then return nil end
    state.checked = true

    local register = manager.Register
    local detached
    manager.Register = function(base, name)
        if name ~= "UiMain" then return register(base, name) end
        detached = XClass(base or XLuaUi, name)
        return detached
    end
    local ok, result = pcall(require, legacyPath)
    manager.Register = register
    if not ok or result ~= detached or type(detached) ~= "table" or type(detached.New) ~= "function" then
        note("The bundled legacy controller could not be loaded.")
        return nil
    end
    state.class = detached
    return detached
end

local function setVisible(control, visible)
    if control and not XTool.UObjIsNil(control) then
        control.gameObject:SetActiveEx(visible)
    end
end

local function addPickerEntry()
    if state.pickerChecked then return end
    state.pickerChecked = true
    local ok, panel = pcall(require, panelPath)
    if not ok or type(panel) ~= "table" then
        note("The client has no compatible lobby coating picker.")
        return
    end
    for _, method in ipairs({
        "GetSortedSkinIdList", "OnDynamicTableEvent", "SetSkinPreview", "ClearSkinPreview",
        "RefreshSkinDisplay", "RefreshSyncBtnState", "OnBtnSyncMainSceneClick",
    }) do
        if type(panel[method]) ~= "function" then return end
    end

    local title = isJapanese() and "4.9 ロビー" or "4.9 Lobby"
    local missing = isJapanese() and "旧ロビー用の部品がありません" or "Classic lobby assets are unavailable"
    local apply = isJapanese() and "適用" or "Apply"
    local disable = isJapanese() and "解除" or "Remove"

    local sorted = panel.GetSortedSkinIdList
    panel.GetSortedSkinIdList = function(self, ...)
        local result = { entry }
        for _, id in ipairs(sorted(self, ...)) do
            if id ~= entry then result[#result + 1] = id end
        end
        return result
    end

    local display = panel.RefreshSkinDisplay
    panel.RefreshSkinDisplay = function(self, ...)
        if self.CurSelectedSkinId ~= entry then return display(self, ...) end
        self.TxtSceneName.text = title
    end

    local buttons = panel.RefreshSyncBtnState
    panel.RefreshSyncBtnState = function(self, ...)
        if self.CurSelectedSkinId ~= entry then
            if self._AscNetLegacyPreviewButton ~= nil then
                setVisible(self.BtnEffectPreview, self._AscNetLegacyPreviewButton)
                self._AscNetLegacyPreviewButton = nil
            end
            return buttons(self, ...)
        end
        if self.BtnEffectPreview and self._AscNetLegacyPreviewButton == nil then
            self._AscNetLegacyPreviewButton = self.BtnEffectPreview.gameObject.activeSelf
        end
        setVisible(self.BtnEffectPreview, false)
        setVisible(self.BtnLinkApply, false)
        setVisible(self.BtnGet, false)
        setVisible(self.BtnSyncMainScene, true)
        self.BtnSyncMainScene:SetName(enabled() and disable or state.available and apply or missing)
        self.BtnSyncMainScene:SetButtonState((enabled() or state.available) and 0 or 3)
    end

    local preview = panel.SetSkinPreview
    panel.SetSkinPreview = function(self, id, ...)
        if id == entry then return self:ClearSkinPreview() end
        return preview(self, id, ...)
    end

    local event = panel.OnDynamicTableEvent
    panel.OnDynamicTableEvent = function(self, action, index, grid, ...)
        if not self.SkinIdList or self.SkinIdList[index] ~= entry then
            return event(self, action, index, grid, ...)
        end
        if action == DYNAMIC_DELEGATE_EVENT.DYNAMIC_GRID_ATINDEX then
            grid:RefreshDisplay(self:GetDisplayMainUiSkinId())
            grid.TxSceneName.text = title
            setVisible(grid.Lock, not state.available and not enabled())
            setVisible(grid.Red, false)
            setVisible(grid.TagUse, state.active)
            grid:SetSelect(index == self.CurSelectedSkinIndex)
            if index == self.CurSelectedSkinIndex then self.CurSelectedSkinGrid = grid end
        elseif action == DYNAMIC_DELEGATE_EVENT.DYNAMIC_GRID_TOUCHED then
            if self.CurSelectedSkinGrid and self.CurSelectedSkinGrid ~= grid then
                self.CurSelectedSkinGrid:SetSelect(false)
            end
            self.CurSelectedSkinIndex = index
            self.CurSelectedSkinId = entry
            self.CurSelectedSkinGrid = grid
            grid:SetSelect(true)
            self:RefreshSkinDisplay()
            self:RefreshSyncBtnState()
            self:ClearSkinPreview()
        else
            return event(self, action, index, grid, ...)
        end
    end

    local sync = panel.OnBtnSyncMainSceneClick
    panel.OnBtnSyncMainSceneClick = function(self, ...)
        if self.CurSelectedSkinId ~= entry then return sync(self, ...) end
        if not enabled() and not state.available then return end
        if type(manager.PopAllThenOpen) ~= "function" then return end
        setEnabled(not enabled())
        self:ClearSkinPreview()
        manager.PopAllThenOpen("UiMain")
    end
end

manager.New = function(name, proxy, ...)
    if name == "UiSceneSettingMain" then
        addPickerEntry()
    elseif name == "UiMain" and proxy then
        state.active = false
        local ok, valid = pcall(hasLegacyPanels, proxy)
        state.available = ok and valid and getLegacyClass() ~= nil
        if state.available and enabled() then
            local created, instance = pcall(state.class.New, name, proxy)
            if created and instance then
                proxy:SetLuaTable(instance)
                state.active = true
                note("Using the bundled legacy lobby.")
                return instance
            end
        end
    end
    return state.original(name, proxy, ...)
end
