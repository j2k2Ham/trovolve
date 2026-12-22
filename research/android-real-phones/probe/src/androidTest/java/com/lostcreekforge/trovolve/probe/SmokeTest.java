package com.lostcreekforge.trovolve.probe;

import static org.junit.Assert.assertTrue;

import android.content.Context;
import android.os.Build;
import android.os.Environment;
import android.util.Log;

import androidx.test.ext.junit.runners.AndroidJUnit4;
import androidx.test.platform.app.InstrumentationRegistry;

import java.io.File;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.util.ArrayList;
import java.util.List;

import org.junit.Test;
import org.junit.runner.RunWith;

/**
 * Checks the way to a phone in Test Lab and back, before any probe measures there (issue #83). It says which phone
 * ran it, whether the app can read the files Test Lab pushes for it, and writes what it found into each folder Test Lab
 * may pull, so that the run shows which of them come back. It measures nothing.
 */
@RunWith(AndroidJUnit4.class)
public final class SmokeTest {
    private static final String TAG = "TrovolveSmoke";

    /** Where research-test-lab.yml has Test Lab push a small file (its --other-files). */
    private static final String[] PUSHED = {
        "/data/local/tmp/trovolve-smoke-in.txt",
        "/sdcard/trovolve-smoke-in.txt",
    };

    /** Writes the report into every folder that takes it, and fails only when none does. */
    @Test
    public void reportsWhatComesAndGoes() throws IOException {
        Context app = InstrumentationRegistry.getInstrumentation().getTargetContext();
        List<File> folders = new ArrayList<>();
        // The app's own folder on shared storage, and Download, which research-test-lab.yml has Test Lab pull.
        folders.add(app.getExternalFilesDir(null));
        folders.add(new File(Environment.getExternalStoragePublicDirectory(Environment.DIRECTORY_DOWNLOADS),
            "trovolve-probe"));

        StringBuilder report = new StringBuilder()
            .append("device ").append(Build.MANUFACTURER).append(' ').append(Build.MODEL)
            .append(" (").append(Build.DEVICE).append(")\n")
            .append("android ").append(Build.VERSION.RELEASE).append(" sdk ").append(Build.VERSION.SDK_INT).append('\n')
            .append("fingerprint ").append(Build.FINGERPRINT).append('\n');
        for (String path : PUSHED) {
            report.append("read ").append(path).append(": ").append(read(path)).append('\n');
        }
        List<File> writable = new ArrayList<>();
        for (File folder : folders) {
            String said = check(folder);
            report.append("write ").append(folder).append(": ").append(said).append('\n');
            if (said.equals("ok")) writable.add(folder);
        }

        String text = report.toString();
        // Logcat comes back with every run, so the report is there even if no folder does.
        Log.i(TAG, text);
        for (File folder : writable) {
            Files.write(new File(folder, "smoke.txt").toPath(), text.getBytes(StandardCharsets.UTF_8));
        }
        assertTrue("No folder took the report:\n" + text, !writable.isEmpty());
    }

    /** The file's first line, or why it could not be read. */
    private static String read(String path) {
        try {
            List<String> lines = Files.readAllLines(new File(path).toPath(), StandardCharsets.UTF_8);
            return lines.isEmpty() ? "ok, empty" : "ok, \"" + lines.get(0) + "\"";
        } catch (IOException | SecurityException e) {
            return e.getClass().getSimpleName() + ": " + e.getMessage();
        }
    }

    /** "ok" when a file can be written in the folder, or why it cannot. */
    private static String check(File folder) {
        if (folder == null) return "no such folder";
        try {
            if (!folder.isDirectory() && !folder.mkdirs()) return "could not make it";
            File probe = new File(folder, "write-check.txt");
            Files.write(probe.toPath(), new byte[] {'o', 'k'});
            return probe.delete() ? "ok" : "written, but could not be deleted";
        } catch (IOException | SecurityException e) {
            return e.getClass().getSimpleName() + ": " + e.getMessage();
        }
    }
}
