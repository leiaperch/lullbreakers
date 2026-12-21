package com.altaxia.lullbreakers;

import android.app.Activity;
import android.util.Log;

import com.tiktok.TikTokBusinessSdk;
import com.tiktok.appevents.base.TTBaseEvent;
import com.unity3d.player.UnityPlayer;

/**
 * Pont entre Unity et le SDK TikTok Business. Unity ne l'appelle qu'après l'accord du joueur dans l'UMP :
 * le SDK n'est ni initialisé ni démarré avant start(), et stop() le vide et l'arrête.
 */
public final class TikTokBridge {
    private static final String TAG = "TikTokBridge";
    private static final String PURCHASE_EVENT = "Purchase";
    private static volatile boolean active;

    private TikTokBridge() {}

    public static void start(String androidAppId, String ttAppId, String appSecret) {
        try {
            Activity activity = UnityPlayer.currentActivity;
            if (activity == null) return;
            if (!TikTokBusinessSdk.isInitialized()) {
                TikTokBusinessSdk.TTConfig config = (appSecret == null || appSecret.isEmpty()
                        ? new TikTokBusinessSdk.TTConfig(activity.getApplicationContext())
                        : new TikTokBusinessSdk.TTConfig(activity.getApplicationContext(), appSecret))
                        .setAppId(androidAppId)
                        .setTTAppId(ttAppId)
                        .disableAutoIapTrack()
                        .disableMonitor()
                        .disableAutoEnhancedDataPostbackEvent();
                TikTokBusinessSdk.initializeSdk(config);
            }
            TikTokBusinessSdk.startTrack();
            active = true;
        } catch (Throwable error) {
            Log.w(TAG, "start failed", error);
        }
    }

    public static void stop() {
        active = false;
        try {
            TikTokBusinessSdk.clearAll();
            TikTokBusinessSdk.destroy();
        } catch (Throwable error) {
            Log.w(TAG, "stop failed", error);
        }
    }

    public static void purchase(String productId, double amount, String currency) {
        if (!active) return;
        try {
            TTBaseEvent event = TTBaseEvent.newBuilder(PURCHASE_EVENT)
                    .addProperty("currency", currency)
                    .addProperty("value", amount)
                    .addProperty("content_type", "product")
                    .addProperty("content_id", productId)
                    .build();
            TikTokBusinessSdk.trackTTEvent(event);
        } catch (Throwable error) {
            Log.w(TAG, "purchase failed", error);
        }
    }
}
