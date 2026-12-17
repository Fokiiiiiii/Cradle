package jp.cradle.link;

import java.util.HashMap;
import java.util.Map;
import java.util.concurrent.Executor;

/**
 * Process-wide downloads that outlive the Activity that started them. Rotation, a theme or language switch and other
 * recreations build a new Activity while the old one's work is still running; the new one finds the job here, shows its
 * real progress and takes its result. One job runs per key at a time, so a second tap never starts the same download
 * over the file the first one is writing. Nothing here survives process death, and nothing then claims to be running.
 */
final class BackgroundJobs {
    interface Work {
        void run(Job job) throws Exception;
    }

    static final class Job {
        final String key;
        final String detail;
        private volatile long done;
        private volatile long total = -1;
        private volatile boolean finished;
        private volatile Throwable error;

        Job(String key, String detail) {
            this.key = key;
            this.detail = detail;
        }

        /** Bytes so far and the full size, -1 when unknown. */
        void progress(long done, long total) {
            this.done = done;
            this.total = total;
            changed();
        }

        long done() { return done; }
        long total() { return total; }
        boolean finished() { return finished; }
        /** Why the work failed, or null when it succeeded or is still running. */
        Throwable error() { return error; }
    }

    /** Each job on its own thread, which no Activity shuts down. */
    static final Executor THREAD = work -> new Thread(work, "background-job").start();

    private static final Map<String, Job> jobs = new HashMap<>();
    private static volatile Runnable watcher;

    private BackgroundJobs() { }

    /**
     * Runs {@code work} on {@code executor} under {@code key}. Returns null, and runs nothing, while a job with that key
     * is still running. A finished job whose result nobody collected is replaced.
     */
    static Job start(String key, String detail, Work work, Executor executor) {
        Job job;
        synchronized (BackgroundJobs.class) {
            Job previous = jobs.get(key);
            if (previous != null && !previous.finished) return null;
            job = new Job(key, detail);
            jobs.put(key, job);
        }
        try {
            executor.execute(() -> {
                Throwable failure = null;
                try {
                    work.run(job);
                } catch (Throwable error) {
                    failure = error;
                }
                finish(job, failure);
            });
        } catch (RuntimeException rejected) {
            finish(job, rejected);
        }
        return job;
    }

    private static void finish(Job job, Throwable failure) {
        synchronized (BackgroundJobs.class) {
            job.error = failure;
            job.finished = true;
        }
        changed();
    }

    /** The running job of {@code key}, or its finished job not yet collected; null when there is none. */
    static synchronized Job find(String key) {
        return jobs.get(key);
    }

    /** Hands out a finished job's result once: the job is removed, and a later call returns null. */
    static synchronized Job collect(String key) {
        Job job = jobs.get(key);
        if (job == null || !job.finished) return null;
        jobs.remove(key);
        return job;
    }

    /** {@code listener} runs on the worker thread after each progress step and once the job ends. */
    static synchronized void watch(Runnable listener) {
        watcher = listener;
    }

    /** Stops notifying {@code listener}, unless a newer Activity already replaced it. */
    static synchronized void unwatch(Runnable listener) {
        if (watcher == listener) watcher = null;
    }

    private static void changed() {
        Runnable listener = watcher;
        if (listener != null) listener.run();
    }
}
