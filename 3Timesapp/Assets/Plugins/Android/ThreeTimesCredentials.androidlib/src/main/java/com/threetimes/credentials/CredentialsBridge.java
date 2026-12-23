package com.threetimes.credentials;

import android.app.Activity;
import android.os.CancellationSignal;

import androidx.credentials.CreateCredentialResponse;
import androidx.credentials.CreatePasswordRequest;
import androidx.credentials.Credential;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.CustomCredential;
import androidx.credentials.GetCredentialRequest;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.GetPasswordOption;
import androidx.credentials.PasswordCredential;
import androidx.credentials.exceptions.CreateCredentialCancellationException;
import androidx.credentials.exceptions.CreateCredentialException;
import androidx.credentials.exceptions.GetCredentialCancellationException;
import androidx.credentials.exceptions.GetCredentialException;
import androidx.credentials.exceptions.NoCredentialException;

import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;

import java.util.Collections;
import java.util.concurrent.Executor;
import java.util.concurrent.Executors;

/**
 * Legătura dintre Unity (C#, DeviceCredentials.cs) și Android Credential Manager:
 * - „Continuă cu Google”: fereastra Google cu conturile de pe telefon → tokenul (verificat apoi de serverul 3Times);
 * - parolele salvate: le propune (doar dacă există, fără fereastră altfel) și le salvează după autentificare.
 * Rezultatul vine în Callback.onResult(kind, a, b), pe alt fir (C# îl mută pe firul principal):
 *   "google"    a = tokenul, b = emailul;   "password" a = emailul, b = parola;   "saved" = parola s-a salvat;
 *   "cancelled" = omul a închis fereastra;  "none" = nu e nimic de propus;       "error" a = motivul.
 */
public final class CredentialsBridge {

    public interface Callback {
        void onResult(String kind, String a, String b);
    }

    private static final Executor EXECUTOR = Executors.newSingleThreadExecutor();

    private CredentialsBridge() {
    }

    /** „Continuă cu Google”, pentru clientul Web al serverului (serverClientId = GOOGLE_CLIENT_ID). */
    public static void signInWithGoogle(final Activity activity, final String serverClientId, final Callback callback) {
        activity.runOnUiThread(() -> {
            try {
                GetSignInWithGoogleOption option = new GetSignInWithGoogleOption.Builder(serverClientId).build();
                GetCredentialRequest request = new GetCredentialRequest.Builder().addCredentialOption(option).build();
                get(activity, request, callback);
            } catch (Throwable t) {
                callback.onResult("error", String.valueOf(t.getMessage()), "");
            }
        });
    }

    /**
     * Parola salvată pentru 3Times și emailul dat (doar pentru el, dacă pe telefon sunt mai multe conturi; gol =
     * oricare); altfel „none”, fără să apară nimic pe ecran.
     */
    public static void getSavedPassword(final Activity activity, final String email, final Callback callback) {
        activity.runOnUiThread(() -> {
            try {
                GetPasswordOption option = email == null || email.isEmpty()
                        ? new GetPasswordOption()
                        : new GetPasswordOption(Collections.singleton(email));
                GetCredentialRequest request = new GetCredentialRequest.Builder()
                        .addCredentialOption(option)
                        .setPreferImmediatelyAvailableCredentials(true)
                        .build();
                get(activity, request, callback);
            } catch (Throwable t) {
                callback.onResult("error", String.valueOf(t.getMessage()), "");
            }
        });
    }

    /** „Salvezi parola?” (Google Password Manager), după o autentificare reușită cu email și parolă. */
    public static void savePassword(final Activity activity, final String email, final String password,
                                    final Callback callback) {
        activity.runOnUiThread(() -> {
            try {
                CredentialManager manager = CredentialManager.create(activity);
                manager.createCredentialAsync(activity, new CreatePasswordRequest(email, password), new CancellationSignal(),
                        EXECUTOR, new CredentialManagerCallback<CreateCredentialResponse, CreateCredentialException>() {
                            @Override
                            public void onResult(CreateCredentialResponse result) {
                                callback.onResult("saved", "", "");
                            }

                            @Override
                            public void onError(CreateCredentialException e) {
                                if (e instanceof CreateCredentialCancellationException) callback.onResult("cancelled", "", "");
                                else callback.onResult("error", e.getType() + ": " + e.getMessage(), "");
                            }
                        });
            } catch (Throwable t) {
                callback.onResult("error", String.valueOf(t.getMessage()), "");
            }
        });
    }

    private static void get(Activity activity, GetCredentialRequest request, final Callback callback) {
        CredentialManager manager = CredentialManager.create(activity);
        manager.getCredentialAsync(activity, request, new CancellationSignal(), EXECUTOR,
                new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                    @Override
                    public void onResult(GetCredentialResponse result) {
                        Credential credential = result.getCredential();
                        if (credential instanceof PasswordCredential) {
                            PasswordCredential p = (PasswordCredential) credential;
                            callback.onResult("password", p.getId(), p.getPassword());
                        } else if (credential instanceof CustomCredential
                                && GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL.equals(credential.getType())) {
                            try {
                                GoogleIdTokenCredential g = GoogleIdTokenCredential.createFrom(credential.getData());
                                callback.onResult("google", g.getIdToken(), g.getId());
                            } catch (Throwable t) {
                                callback.onResult("error", "Răspuns Google necunoscut: " + t.getMessage(), "");
                            }
                        } else {
                            callback.onResult("error", "Răspuns neașteptat: " + credential.getType(), "");
                        }
                    }

                    @Override
                    public void onError(GetCredentialException e) {
                        if (e instanceof GetCredentialCancellationException) callback.onResult("cancelled", "", "");
                        else if (e instanceof NoCredentialException) callback.onResult("none", "", "");
                        else callback.onResult("error", e.getType() + ": " + e.getMessage(), "");
                    }
                });
    }
}
