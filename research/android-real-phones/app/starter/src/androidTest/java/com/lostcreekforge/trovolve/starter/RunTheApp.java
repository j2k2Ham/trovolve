package com.lostcreekforge.trovolve.starter;

import static org.junit.Assert.assertEquals;

import android.os.ParcelFileDescriptor;
import android.util.Log;

import androidx.test.ext.junit.runners.AndroidJUnit4;
import androidx.test.platform.app.InstrumentationRegistry;

import java.io.BufferedReader;
import java.io.IOException;
import java.io.InputStreamReader;
import java.nio.charset.StandardCharsets;

import org.junit.Test;
import org.junit.runner.RunWith;

/**
 * Runs the script Test Lab pushed to the phone (run-app.sh) with a shell's rights, which is how adb starts Trovolve on
 * GitHub's emulators. The script starts the real app and keeps what it wrote; all this does is wait for its last word.
 */
@RunWith(AndroidJUnit4.class)
public final class RunTheApp {
    /** Passes when the script came to its end, whatever the app found: that is judged from what it wrote. */
    @Test
    public void runsTheScriptToItsEnd() throws IOException {
        ParcelFileDescriptor said = InstrumentationRegistry.getInstrumentation().getUiAutomation()
            .executeShellCommand("sh /data/local/tmp/run-app.sh");
        String last = "";
        try (BufferedReader lines = new BufferedReader(new InputStreamReader(
                new ParcelFileDescriptor.AutoCloseInputStream(said), StandardCharsets.UTF_8))) {
            for (String line; (line = lines.readLine()) != null; ) {
                Log.i("TrovolveStarter", line);
                if (!line.isEmpty()) last = line;
            }
        }
        assertEquals("the script's last word", "done", last);
    }
}
