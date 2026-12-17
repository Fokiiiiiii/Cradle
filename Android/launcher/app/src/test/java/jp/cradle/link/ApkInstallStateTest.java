package jp.cradle.link;

import static org.junit.Assert.assertEquals;
import org.junit.Test;

public final class ApkInstallStateTest {
    @Test public void waitsWhileTheSystemPromptIsActive() {
        assertEquals(ApkInstallState.Action.WAIT, ApkInstallState.resume(true, true, false, true, true));
        assertEquals(ApkInstallState.Action.WAIT, ApkInstallState.resume(true, true, false, false, false));
    }

    @Test public void leavesACommittedSessionToTheInstaller() {
        assertEquals(ApkInstallState.Action.CLEAR, ApkInstallState.resume(false, true, true, false, true));
    }

    @Test public void installsOnlyAfterTheOldPackageIsGone() {
        assertEquals(ApkInstallState.Action.INSTALL, ApkInstallState.resume(false, true, false, false, true));
        assertEquals(ApkInstallState.Action.CANCEL, ApkInstallState.resume(true, true, false, false, true));
        assertEquals(ApkInstallState.Action.CANCEL, ApkInstallState.resume(false, false, false, false, true));
    }
}
