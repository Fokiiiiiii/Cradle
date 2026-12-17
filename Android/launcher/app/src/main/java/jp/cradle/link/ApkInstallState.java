package jp.cradle.link;

final class ApkInstallState {
    enum Action { WAIT, INSTALL, CANCEL, CLEAR }

    private ApkInstallState() { }

    static Action resume(boolean installed, boolean sessionExists, boolean sealed, boolean promptActive, boolean focused) {
        if (!sessionExists) return Action.CANCEL;
        if (sealed) return Action.CLEAR;
        if (!installed) return Action.INSTALL;
        return promptActive || !focused ? Action.WAIT : Action.CANCEL;
    }
}
