package org.arimms.quest;

import android.app.Activity;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.net.Uri;
import android.os.SystemClock;
import android.view.InputDevice;
import android.view.MotionEvent;
import android.view.View;
import android.view.ViewGroup;
import android.view.inputmethod.EditorInfo;
import android.view.inputmethod.InputConnection;
import android.webkit.WebResourceError;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.FrameLayout;
import java.io.ByteArrayInputStream;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.concurrent.atomic.AtomicReference;

public final class LocalGrafanaWebView {
    private static final String DASHBOARD_PATH = "/d/arimms-saved-nodes/ar-imms-saved-node-samples";
    private final Activity activity;
    private final int width;
    private final int height;
    private final AtomicBoolean framePending = new AtomicBoolean();
    private final AtomicReference<byte[]> frame = new AtomicReference<>();
    private volatile boolean pageReady;
    private volatile boolean closed;
    private volatile String error;
    private WebView web;
    private Bitmap bitmap;
    private Canvas canvas;
    private int[] pixels;

    public LocalGrafanaWebView(Activity activity, String url, int width, int height) {
        if (!isDashboard(Uri.parse(url))) {
            throw new IllegalArgumentException("Only the local Grafana sample dashboard can be opened.");
        }
        this.activity = activity;
        this.width = width;
        this.height = height;
        activity.runOnUiThread(() -> create(url));
    }

    private void create(String url) {
        if (closed) return;
        try {
            web = new WebView(activity) {
                @Override public boolean onCheckIsTextEditor() { return false; }
                @Override public InputConnection onCreateInputConnection(EditorInfo attributes) { return null; }
            };
            web.setFocusable(false);
            web.setFocusableInTouchMode(false);
            web.setDescendantFocusability(ViewGroup.FOCUS_BLOCK_DESCENDANTS);
            web.setBackgroundColor(0xff111217);
            web.setLayerType(View.LAYER_TYPE_SOFTWARE, null);
            web.setHorizontalScrollBarEnabled(false);
            web.setVerticalScrollBarEnabled(false);
            web.setTranslationX(-width * 2f);
            WebSettings settings = web.getSettings();
            settings.setJavaScriptEnabled(true);
            settings.setDomStorageEnabled(true);
            settings.setAllowFileAccess(false);
            settings.setAllowContentAccess(false);
            settings.setSupportMultipleWindows(false);
            settings.setJavaScriptCanOpenWindowsAutomatically(false);
            settings.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
            web.setWebViewClient(new WebViewClient() {
                @Override public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest request) {
                    return !isDashboard(request.getUrl());
                }

                @Override public WebResourceResponse shouldInterceptRequest(WebView view, WebResourceRequest request) {
                    if (isLocalOrigin(request.getUrl())) return null;
                    return new WebResourceResponse("text/plain", "utf-8", 403, "Blocked",
                        java.util.Collections.emptyMap(), new ByteArrayInputStream(new byte[0]));
                }

                @Override public void onPageFinished(WebView view, String finishedUrl) {
                    if (!closed && error == null && isDashboard(Uri.parse(finishedUrl))) {
                        view.postVisualStateCallback(0, new WebView.VisualStateCallback() {
                            @Override public void onComplete(long requestId) {
                                if (!closed) pageReady = true;
                            }
                        });
                    }
                }

                @Override public void onReceivedError(WebView view, WebResourceRequest request, WebResourceError failure) {
                    if (request.isForMainFrame()) error = "Grafana is unavailable. Check USB and the local Grafana server.";
                }

                @Override public void onReceivedHttpError(WebView view, WebResourceRequest request, WebResourceResponse failure) {
                    if (request.isForMainFrame()) error = "Grafana returned HTTP " + failure.getStatusCode() + ".";
                }
            });
            ViewGroup root = activity.findViewById(android.R.id.content);
            root.addView(web, new FrameLayout.LayoutParams(width, height));
            bitmap = Bitmap.createBitmap(width, height, Bitmap.Config.ARGB_8888);
            canvas = new Canvas(bitmap);
            pixels = new int[width * height];
            web.loadUrl(url);
        } catch (RuntimeException failure) {
            error = "Android could not start the Grafana WebView.";
        }
    }

    private static boolean isLocalOrigin(Uri uri) {
        return "http".equals(uri.getScheme()) && "127.0.0.1".equals(uri.getHost()) &&
            uri.getPort() == 44258 && uri.getUserInfo() == null;
    }

    private static boolean isDashboard(Uri uri) {
        return isLocalOrigin(uri) && DASHBOARD_PATH.equals(uri.getPath());
    }

    public String getError() { return error; }

    public byte[] takeFrame() { return frame.getAndSet(null); }

    public void requestFrame() {
        if (!pageReady || closed || error != null || !framePending.compareAndSet(false, true)) return;
        activity.runOnUiThread(() -> {
            try {
                if (closed || web == null || web.getWidth() == 0 || !web.isShown()) return;
                bitmap.eraseColor(0xff111217);
                web.draw(canvas);
                bitmap.getPixels(pixels, 0, width, 0, 0, width, height);
                byte[] rgba = new byte[pixels.length * 4];
                for (int i = 0, j = 0; i < pixels.length; i++) {
                    int pixel = pixels[i];
                    rgba[j++] = (byte)(pixel >> 16);
                    rgba[j++] = (byte)(pixel >> 8);
                    rgba[j++] = (byte)pixel;
                    rgba[j++] = (byte)(pixel >>> 24);
                }
                frame.set(rgba);
            } catch (RuntimeException failure) {
                error = "Android could not draw the Grafana dashboard.";
            } finally {
                framePending.set(false);
            }
        });
    }

    public void tap(float x, float y) {
        activity.runOnUiThread(() -> {
            if (closed || web == null || !pageReady) return;
            long now = SystemClock.uptimeMillis();
            sendTouch(now, MotionEvent.ACTION_DOWN, x, y);
            sendTouch(now, MotionEvent.ACTION_UP, x, y);
        });
    }

    private void sendTouch(long downTime, int action, float x, float y) {
        MotionEvent event = MotionEvent.obtain(downTime, SystemClock.uptimeMillis(), action, x, y, 0);
        event.setSource(InputDevice.SOURCE_TOUCHSCREEN);
        try { web.dispatchTouchEvent(event); }
        finally { event.recycle(); }
    }

    public void scroll(float xFraction, float yFraction, float fraction) {
        if (!Float.isFinite(xFraction) || !Float.isFinite(yFraction) || !Float.isFinite(fraction)) return;
        String script = "(() => {" +
            "const dx=" + xFraction + "*innerWidth, dy=" + yFraction + "*innerHeight;" +
            "const delta=" + fraction + "*innerHeight;" +
            "let target=document.elementFromPoint(dx,dy);" +
            "while(target && target!==document.body && target!==document.documentElement" +
            " && !(target.clientHeight>0 && target.scrollHeight>target.clientHeight" +
            " && /auto|scroll/.test(getComputedStyle(target).overflowY))) target=target.parentElement;" +
            "if(!target||target===document.body||target===document.documentElement) target=document.scrollingElement;" +
            "if(target) target.scrollTop+=delta;" +
            "})()";
        activity.runOnUiThread(() -> {
            if (!closed && web != null && pageReady) web.evaluateJavascript(script, null);
        });
    }

    public void dispose() {
        closed = true;
        frame.set(null);
        activity.runOnUiThread(() -> {
            if (web != null) {
                web.stopLoading();
                if (web.getParent() instanceof ViewGroup) ((ViewGroup)web.getParent()).removeView(web);
                web.destroy();
            }
            if (bitmap != null) bitmap.recycle();
        });
    }
}
