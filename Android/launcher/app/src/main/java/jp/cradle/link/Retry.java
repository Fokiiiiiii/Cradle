package jp.cradle.link;

import java.io.EOFException;
import java.io.IOException;
import java.io.InterruptedIOException;
import java.net.ConnectException;
import java.net.NoRouteToHostException;
import java.net.ProtocolException;
import java.net.SocketException;
import java.net.SocketTimeoutException;
import javax.net.ssl.SSLException;
import javax.net.ssl.SSLHandshakeException;
import javax.net.ssl.SSLPeerUnverifiedException;

/** A few bounded retries for what a flaky connection causes; anything else (a 404, a bad checksum, no network) fails at once. */
final class Retry {
    interface Attempt<T> {
        T run() throws IOException;
    }

    /** A response that is not 200 once the redirects are followed. */
    static final class HttpStatus extends IOException {
        final int code;

        HttpStatus(int code) {
            super("HTTP " + code);
            this.code = code;
        }
    }

    private Retry() { }

    static boolean transientFailure(IOException failure) {
        if (failure instanceof HttpStatus) return ((HttpStatus) failure).code >= 500;
        if (failure instanceof ConnectException || failure instanceof NoRouteToHostException) return false;
        if (failure instanceof SocketTimeoutException || failure instanceof SocketException || failure instanceof EOFException) return true;
        // Android's HTTP stack reports a body cut short by a dropped connection as "unexpected end of stream", and a TLS
        // connection reset mid-download as an SSLException; both are the same flaky network, so the download resumes.
        if (failure instanceof ProtocolException) return failure.getMessage() != null && failure.getMessage().contains("unexpected end of stream");
        return failure instanceof SSLException && !(failure instanceof SSLHandshakeException) && !(failure instanceof SSLPeerUnverifiedException);
    }

    /** Runs {@code attempt} up to {@code attempts} times, waiting {@code delayMillis} times the attempt number between tries. */
    static <T> T run(int attempts, long delayMillis, Attempt<T> attempt) throws IOException {
        for (int number = 1; ; number++) {
            try {
                return attempt.run();
            } catch (IOException failure) {
                if (number >= attempts || !transientFailure(failure)) throw failure;
            }
            try {
                Thread.sleep(delayMillis * number);
            } catch (InterruptedException interrupted) {
                Thread.currentThread().interrupt();
                throw new InterruptedIOException("Interrupted");
            }
        }
    }
}
