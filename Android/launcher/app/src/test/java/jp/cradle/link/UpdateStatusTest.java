package jp.cradle.link;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertTrue;

import java.util.Arrays;
import org.junit.Test;

public class UpdateStatusTest {
    @Test
    public void anEndedUpdateGivesItsResultAndNoProgress() {
        assertEquals("0", UpdateStatus.parse("0").result);
        assertEquals("3", UpdateStatus.parse("3").result);
        assertEquals("interrupted", UpdateStatus.parse("interrupted\n").result);
        assertTrue(UpdateStatus.parse("0").phases.isEmpty());
        assertNull(UpdateStatus.parse("0").step);
    }

    @Test
    public void aRunningUpdateGivesItsStepAndPhasesButNoResult() {
        UpdateStatus status = UpdateStatus.parse("step=Installing\r\nphase=prepare status=ok\nphase=ubuntu status=running\n");
        assertNull(status.result);
        assertEquals("Installing", status.step);
        assertEquals(Arrays.asList("phase=prepare status=ok", "phase=ubuntu status=running"), status.phases);
        assertEquals("Downloading Infinite-Loop-Server.zip 40%", UpdateStatus.parse("step=Downloading Infinite-Loop-Server.zip 40%").step);
    }

    @Test
    public void nothingPrintedMeansStillRunningWithNothingNewToShow() {
        UpdateStatus status = UpdateStatus.parse("");
        assertNull(status.result);
        assertNull(status.step);
        assertTrue(status.phases.isEmpty());
        assertNull(UpdateStatus.parse(null).result);
        assertNull(UpdateStatus.parse("step=\n").step);
    }
}
