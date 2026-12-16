package com.blackstarstudio.cannibalcafe;

import android.app.Activity;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.util.Base64;
import androidx.annotation.Keep;
import androidx.credentials.ClearCredentialStateRequest;
import androidx.credentials.Credential;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.GetCredentialRequest;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.exceptions.ClearCredentialException;
import androidx.credentials.exceptions.GetCredentialException;
import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;
import com.unity3d.player.UnityPlayer;
import java.nio.charset.StandardCharsets;
import java.security.KeyStore;
import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.SecretKey;
import javax.crypto.spec.GCMParameterSpec;

@Keep
public final class CafeAccounts {
    private static final String ALIAS = "CannibalCafe.PlayFab";

    public static void signIn(String receiver, String requestId, String webClientId) {
        Activity activity = UnityPlayer.currentActivity;
        activity.runOnUiThread(() -> {
            try {
                GetCredentialRequest request = new GetCredentialRequest.Builder()
                    .addCredentialOption(new GetSignInWithGoogleOption.Builder(webClientId)
                        .setNonce(requestId).build()).build();
                CredentialManager.create(activity).getCredentialAsync(activity, request, null,
                    activity::runOnUiThread,
                    new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                        @Override public void onResult(GetCredentialResponse response) {
                            try {
                                Credential credential = response.getCredential();
                                GoogleIdTokenCredential google = GoogleIdTokenCredential.createFrom(credential.getData());
                                send(receiver, requestId, google.getIdToken());
                            } catch (Exception error) {
                                send(receiver, requestId, "");
                            }
                        }
                        @Override public void onError(GetCredentialException error) {
                            send(receiver, requestId, "");
                        }
                    });
            } catch (RuntimeException error) {
                send(receiver, requestId, "");
            }
        });
    }

    private static void send(String receiver, String requestId, String token) {
        UnityPlayer.UnitySendMessage(receiver, "OnGoogleIdentity", requestId + ":" + token);
    }

    public static void signOut() {
        Activity activity = UnityPlayer.currentActivity;
        CredentialManager.create(activity).clearCredentialStateAsync(new ClearCredentialStateRequest(),
            null, activity::runOnUiThread, new CredentialManagerCallback<Void, ClearCredentialException>() {
                @Override public void onResult(Void ignored) {}
                @Override public void onError(ClearCredentialException error) {}
            });
    }

    private static SecretKey sessionKey() throws Exception {
        KeyStore store = KeyStore.getInstance("AndroidKeyStore");
        store.load(null);
        if (store.containsAlias(ALIAS)) return (SecretKey) store.getKey(ALIAS, null);
        KeyGenerator generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore");
        generator.init(new KeyGenParameterSpec.Builder(ALIAS,
            KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
            .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
            .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build());
        return generator.generateKey();
    }

    public static String encrypt(String ticket) throws Exception {
        Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
        cipher.init(Cipher.ENCRYPT_MODE, sessionKey());
        byte[] ciphertext = cipher.doFinal(ticket.getBytes(StandardCharsets.UTF_8));
        return Base64.encodeToString(cipher.getIV(), Base64.NO_WRAP) + ":" +
            Base64.encodeToString(ciphertext, Base64.NO_WRAP);
    }

    public static String decrypt(String stored) throws Exception {
        String[] parts = stored.split(":", 2);
        Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
        cipher.init(Cipher.DECRYPT_MODE, sessionKey(),
            new GCMParameterSpec(128, Base64.decode(parts[0], Base64.NO_WRAP)));
        return new String(cipher.doFinal(Base64.decode(parts[1], Base64.NO_WRAP)), StandardCharsets.UTF_8);
    }
}
