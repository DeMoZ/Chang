package com.roman.kolychev.chang.gamewebview;

import android.app.Activity;
import android.content.Intent;
import android.net.Uri;
import android.os.Build;
import android.util.Log;
import android.view.KeyEvent;
import android.view.ViewGroup;
import android.webkit.RenderProcessGoneDetail;
import android.webkit.WebResourceRequest;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.FrameLayout;
import android.window.OnBackInvokedCallback;
import android.window.OnBackInvokedDispatcher;

import androidx.webkit.JavaScriptReplyProxy;
import androidx.webkit.WebMessageCompat;
import androidx.webkit.WebViewCompat;
import androidx.webkit.WebViewFeature;

import java.lang.reflect.Method;
import java.util.Collections;
import java.util.HashSet;
import java.util.Locale;
import java.util.Set;

public final class GameWebViewBridge {
    private static final String TAG = "ChangGameWebView";
    private static final String JS_OBJECT = "changHost";
    private static final String METHOD_MESSAGE = "OnWebViewMessage";
    private static final String METHOD_BACK = "OnWebViewBack";
    private static final String METHOD_CRASH = "OnWebViewCrash";

    private static FrameLayout container;
    private static WebView webView;
    private static JavaScriptReplyProxy replyProxy;
    private static String receiver;
    private static String gameOrigin;
    private static final Set<String> allowedOrigins = new HashSet<>();

    private GameWebViewBridge() {
    }

    public static void open(final Activity activity, final String url, final String origin, final String objectName,
            final String extraOrigins) {
        activity.runOnUiThread(() -> {
            try {
                closeOnUiThread();
                receiver = objectName;
                gameOrigin = origin.toLowerCase(Locale.ROOT);
                allowedOrigins.clear();
                allowedOrigins.add(gameOrigin);
                if (extraOrigins != null) {
                    for (String extra : extraOrigins.split(",")) {
                        String trimmed = extra.trim().toLowerCase(Locale.ROOT);
                        if (!trimmed.isEmpty()) {
                            allowedOrigins.add(trimmed);
                        }
                    }
                }

                if (!WebViewFeature.isFeatureSupported(WebViewFeature.WEB_MESSAGE_LISTENER)) {
                    Log.e(TAG, "WEB_MESSAGE_LISTENER is not supported by this WebView");
                    notifyUnity(METHOD_CRASH, "");
                    return;
                }

                WebView view = new WebView(activity);
                WebSettings settings = view.getSettings();
                settings.setJavaScriptEnabled(true);
                settings.setDomStorageEnabled(true);
                settings.setMediaPlaybackRequiresUserGesture(false);
                view.setBackgroundColor(0xFF000000);
                view.setFocusable(true);
                view.setFocusableInTouchMode(true);

                view.setWebViewClient(new WebViewClient() {
                    @Override
                    public boolean shouldOverrideUrlLoading(WebView v, WebResourceRequest request) {
                        if (!request.isForMainFrame() || isAllowedOrigin(request.getUrl())) {
                            return false;
                        }

                        openExternal(activity, request.getUrl());
                        return true;
                    }

                    @Override
                    public boolean onRenderProcessGone(WebView v, RenderProcessGoneDetail detail) {
                        Log.w(TAG, "render process gone, crashed=" + detail.didCrash());
                        closeOnUiThread();
                        notifyUnity(METHOD_CRASH, "");
                        return true;
                    }
                });

                view.setOnKeyListener((v, keyCode, event) -> {
                    if (keyCode != KeyEvent.KEYCODE_BACK) {
                        return false;
                    }

                    if (event.getAction() == KeyEvent.ACTION_UP) {
                        notifyUnity(METHOD_BACK, "");
                    }
                    return true;
                });

                WebViewCompat.addWebMessageListener(view, JS_OBJECT, Collections.singleton(gameOrigin),
                        (WebView v, WebMessageCompat message, Uri sourceOrigin, boolean isMainFrame, JavaScriptReplyProxy proxy) -> {
                            if (!isMainFrame || message.getType() != WebMessageCompat.TYPE_STRING || message.getData() == null) {
                                return;
                            }

                            replyProxy = proxy;
                            notifyUnity(METHOD_MESSAGE, message.getData());
                        });

                FrameLayout layout = new FrameLayout(activity);
                layout.setBackgroundColor(0xFF000000);
                layout.addView(view, new FrameLayout.LayoutParams(
                        ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));
                activity.addContentView(layout, new ViewGroup.LayoutParams(
                        ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));

                container = layout;
                webView = view;
                registerBackCallback(activity);
                view.loadUrl(url);
                view.requestFocus();
            } catch (Exception e) {
                Log.e(TAG, "open failed", e);
                closeOnUiThread();
                notifyUnity(METHOD_CRASH, "");
            }
        });
    }

    public static void send(final Activity activity, final String message) {
        activity.runOnUiThread(() -> {
            JavaScriptReplyProxy proxy = replyProxy;
            if (proxy == null || webView == null) {
                return;
            }

            try {
                proxy.postMessage(message);
            } catch (Exception e) {
                Log.w(TAG, "send failed: " + e.getClass().getSimpleName());
            }
        });
    }

    public static void close(final Activity activity) {
        activity.runOnUiThread(() -> {
            closeOnUiThread();
            receiver = null;
        });
    }

    private static void closeOnUiThread() {
        unregisterBackCallback();
        replyProxy = null;
        WebView view = webView;
        FrameLayout layout = container;
        webView = null;
        container = null;

        if (layout != null && layout.getParent() instanceof ViewGroup) {
            ((ViewGroup) layout.getParent()).removeView(layout);
        }

        if (view != null) {
            view.stopLoading();
            view.setWebViewClient(new WebViewClient());
            view.removeAllViews();
            view.destroy();
        }
    }

    private static void registerBackCallback(Activity activity) {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU) {
            return;
        }

        Api33Back.register(activity);
    }

    private static void unregisterBackCallback() {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU) {
            return;
        }

        Api33Back.unregister();
    }

    private static final class Api33Back {
        private static OnBackInvokedDispatcher dispatcher;
        private static OnBackInvokedCallback callback;

        static void register(Activity activity) {
            OnBackInvokedDispatcher d = activity.getOnBackInvokedDispatcher();
            OnBackInvokedCallback cb = () -> notifyUnity(METHOD_BACK, "");
            d.registerOnBackInvokedCallback(OnBackInvokedDispatcher.PRIORITY_OVERLAY, cb);
            dispatcher = d;
            callback = cb;
        }

        static void unregister() {
            OnBackInvokedDispatcher d = dispatcher;
            OnBackInvokedCallback cb = callback;
            dispatcher = null;
            callback = null;
            if (d == null || cb == null) {
                return;
            }

            try {
                d.unregisterOnBackInvokedCallback(cb);
            } catch (Exception e) {
                Log.w(TAG, "unregister back callback failed: " + e.getClass().getSimpleName());
            }
        }
    }

    private static boolean isAllowedOrigin(Uri uri) {
        if (uri.getScheme() == null || uri.getEncodedAuthority() == null) {
            return false;
        }

        String origin = uri.getScheme() + "://" + uri.getEncodedAuthority();
        return allowedOrigins.contains(origin.toLowerCase(Locale.ROOT));
    }

    private static void openExternal(Activity activity, Uri uri) {
        try {
            activity.startActivity(new Intent(Intent.ACTION_VIEW, uri));
        } catch (Exception e) {
            Log.w(TAG, "external open failed: " + e.getClass().getSimpleName());
        }
    }

    private static void notifyUnity(String method, String message) {
        if (receiver == null) {
            return;
        }

        try {
            Class<?> unityPlayer = Class.forName("com.unity3d.player.UnityPlayer");
            Method sendMessage = unityPlayer.getMethod("UnitySendMessage", String.class, String.class, String.class);
            sendMessage.invoke(null, receiver, method, message);
        } catch (Exception e) {
            Log.e(TAG, "UnitySendMessage failed", e);
        }
    }
}
