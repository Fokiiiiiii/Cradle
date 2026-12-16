package jp.cradle.link;

import java.io.IOException;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import org.junit.Test;
import static org.junit.Assert.*;

public final class InstallSessionTest {
    @Test public void retryReclaimsInterruptedCopiesAndKeepsPendingConfirmation() throws IOException {
        List<Integer> abandoned = new ArrayList<>();
        AppUpdater.recoverInstallSession(17, false, -1, -1, -1, abandoned::add);
        assertThrows(IOException.class, () -> AppUpdater.recoverInstallSession(23, true, -1, -1, -1, abandoned::add));
        assertThrows(IOException.class, () -> AppUpdater.recoverInstallSession(24, false, 24, -1, -1, abandoned::add));
        assertThrows(IOException.class, () -> AppUpdater.recoverInstallSession(25, false, -1, 25, -1, abandoned::add));
        AppUpdater.recoverInstallSession(26, false, 26, 26, 26, abandoned::add);
        assertThrows(IOException.class, () -> AppUpdater.recoverInstallSession(27, true, 27, 27, 27, abandoned::add));
        assertEquals(Arrays.asList(17, 26), abandoned);
    }

    @Test public void interruptedUninstallRestoresOriginalAfterReturningToLauncher() {
        assertEquals(ApkResourceSwap.UninstallAction.RESTORE, ApkResourceSwap.afterUninstall(true, false, true));
        assertEquals(ApkResourceSwap.UninstallAction.WAIT, ApkResourceSwap.afterUninstall(true, true, true));
        assertEquals(ApkResourceSwap.UninstallAction.WAIT, ApkResourceSwap.afterUninstall(true, false, false));
        assertEquals(ApkResourceSwap.UninstallAction.INSTALL, ApkResourceSwap.afterUninstall(false, false, true));
    }
}
