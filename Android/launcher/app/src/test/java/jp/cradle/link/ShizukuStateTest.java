package jp.cradle.link;

import static org.junit.Assert.assertEquals;

import org.junit.Test;

public final class ShizukuStateTest {
    @Test
    public void eachAnswerHasItsOwnState() {
        assertEquals(ShizukuState.MISSING, ShizukuState.of(false, true, Boolean.TRUE, true));
        assertEquals(ShizukuState.CHECKING, ShizukuState.of(true, true, null, false));
        assertEquals(ShizukuState.RUNNING, ShizukuState.of(true, false, Boolean.TRUE, false));
        assertEquals(ShizukuState.STOPPED, ShizukuState.of(true, false, Boolean.FALSE, false));
        assertEquals(ShizukuState.UNAUTHORIZED, ShizukuState.of(true, false, null, true));
        assertEquals(ShizukuState.UNKNOWN, ShizukuState.of(true, false, null, false));
    }

    @Test
    public void noAnswerIsCheckedAgainNotBlamedOnShizuku() {
        assertEquals(ShizukuState.Next.CHECK_AGAIN, ShizukuState.UNKNOWN.next());
        assertEquals(ShizukuState.Next.OPEN_SHIZUKU, ShizukuState.UNAUTHORIZED.next());
        assertEquals(ShizukuState.Next.OPEN_SHIZUKU, ShizukuState.STOPPED.next());
        assertEquals(ShizukuState.Next.WAIT, ShizukuState.CHECKING.next());
        assertEquals(ShizukuState.Next.INSTALL, ShizukuState.MISSING.next());
        assertEquals(ShizukuState.Next.NONE, ShizukuState.RUNNING.next());
    }
}
