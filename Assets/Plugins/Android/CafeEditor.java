package com.blackstarstudio.cannibalcafe;

import android.app.Activity;
import android.content.Context;
import android.graphics.Rect;
import android.os.Build;
import android.text.Editable;
import android.text.InputFilter;
import android.text.InputType;
import android.text.TextWatcher;
import android.view.KeyEvent;
import android.view.View;
import android.view.ViewGroup;
import android.view.WindowInsets;
import android.view.inputmethod.EditorInfo;
import android.view.inputmethod.InputMethodManager;
import android.widget.EditText;
import androidx.annotation.Keep;
import com.unity3d.player.UnityPlayer;
import java.util.concurrent.atomic.AtomicReference;

// A native IME connection for the two fields with a keyboard action. Unity's
// TouchScreenKeyboard can report Done for Android Back, including with Gboard.
// Only an explicit editor action or a physical Enter can advance or send.
// The actual field, selection and caret are drawn by TMP in the game's canvas.
@Keep
public final class CafeEditor {
    @Keep
    public static final class State {
        public final String text;
        public final int position, height, result;
        State(EditText field, int height, int result) {
            text = field == null ? "" : field.getText().toString();
            position = field == null ? 0 : field.getSelectionEnd();
            this.height = height;
            this.result = result;
        }
    }

    private final Activity activity = UnityPlayer.currentActivity;
    private final AtomicReference<State> pending = new AtomicReference<>();
    private final Rect visible = new Rect();
    private EditText field;
    private View originalFocus;
    private InputMethodManager keyboard;
    private int height, hiddenSamples;
    private boolean finished;

    public CafeEditor(String initial, int limit, boolean chat) {
        activity.runOnUiThread(() -> {
            try { open(initial, limit, chat); }
            catch (RuntimeException unavailable) { finish(-1); }
        });
    }

    private void open(String initial, int limit, boolean chat) {
        ViewGroup root = activity.findViewById(android.R.id.content);
        originalFocus = activity.getCurrentFocus();
        keyboard = (InputMethodManager)activity.getSystemService(Context.INPUT_METHOD_SERVICE);
        field = new EditText(activity) {
            @Override protected void onSelectionChanged(int start, int end) {
                super.onSelectionChanged(start, end);
                update();
            }
            @Override public boolean onKeyPreIme(int code, KeyEvent event) {
                if (code == KeyEvent.KEYCODE_BACK && event.getAction() == KeyEvent.ACTION_UP) {
                    finish(2);
                    return true;
                }
                return super.onKeyPreIme(code, event);
            }
        };
        field.setSingleLine(true);
        field.setInputType(InputType.TYPE_CLASS_TEXT | (chat ?
            InputType.TYPE_TEXT_VARIATION_SHORT_MESSAGE | InputType.TYPE_TEXT_FLAG_AUTO_CORRECT |
            InputType.TYPE_TEXT_FLAG_CAP_SENTENCES : InputType.TYPE_TEXT_VARIATION_EMAIL_ADDRESS));
        field.setImeOptions(EditorInfo.IME_FLAG_NO_FULLSCREEN | EditorInfo.IME_FLAG_NO_EXTRACT_UI |
            (chat ? EditorInfo.IME_ACTION_SEND : EditorInfo.IME_ACTION_GO));
        field.setFilters(new InputFilter[] { new InputFilter.LengthFilter(limit) });
        field.setText(initial);
        field.setSelection(field.length());
        field.setFocusableInTouchMode(true);
        field.setBackground(null);
        field.setAlpha(0f);
        field.setSaveEnabled(false);
        field.setCursorVisible(false);
        field.addTextChangedListener(new TextWatcher() {
            @Override public void beforeTextChanged(CharSequence s, int start, int count, int after) {}
            @Override public void onTextChanged(CharSequence s, int start, int before, int count) {}
            @Override public void afterTextChanged(Editable s) { update(); }
        });
        field.setOnEditorActionListener((view, action, key) -> {
            boolean enter = key != null && (key.getKeyCode() == KeyEvent.KEYCODE_ENTER ||
                key.getKeyCode() == KeyEvent.KEYCODE_NUMPAD_ENTER);
            if (!enter && action != EditorInfo.IME_ACTION_SEND && action != EditorInfo.IME_ACTION_GO &&
                action != EditorInfo.IME_ACTION_DONE && action != EditorInfo.IME_ACTION_NEXT) return false;
            if (key == null || key.getAction() == KeyEvent.ACTION_DOWN) finish(1);
            return true;
        });
        root.addView(field, new ViewGroup.LayoutParams(1, 1));
        if (!field.requestFocus()) { finish(-1); return; }
        field.post(() -> {
            if (finished) return;
            keyboard.showSoftInput(field, InputMethodManager.SHOW_IMPLICIT);
            measure();
        });
        update();
    }

    private void measure() {
        if (finished) return;
        View window = activity.getWindow().getDecorView();
        int bottom;
        if (Build.VERSION.SDK_INT >= 30 && field.getRootWindowInsets() != null) {
            bottom = field.getRootWindowInsets().getInsets(WindowInsets.Type.ime()).bottom;
        } else {
            window.getWindowVisibleDisplayFrame(visible);
            bottom = window.getHeight() - visible.bottom;
            if (bottom < window.getHeight() / 6) bottom = 0;
        }
        // Some keyboards briefly resize to zero when switching to the emoji pane.
        if (bottom > 0) {
            hiddenSamples = 0;
            if (bottom != height) { height = bottom; update(); }
        } else if (height > 0 && ++hiddenSamples >= 3) {
            finish(2);
            return;
        }
        field.postDelayed(this::measure, 55);
    }

    private void update() {
        if (!finished && field != null) pending.set(new State(field, height, 0));
    }

    private void finish(int result) {
        if (finished) return;
        finished = true;
        if (result != 0) pending.set(new State(field, 0, result));
        if (field == null) return;
        boolean restore = field.hasFocus();
        if (restore && keyboard != null) keyboard.hideSoftInputFromWindow(field.getWindowToken(), 0);
        if (field.getParent() instanceof ViewGroup) ((ViewGroup)field.getParent()).removeView(field);
        if (restore && originalFocus != null) originalFocus.requestFocus();
        field = null;
        originalFocus = null;
    }

    public Object read() { return pending.getAndSet(null); }

    public void select(int position) {
        activity.runOnUiThread(() -> {
            if (!finished && field != null) field.setSelection(Math.max(0, Math.min(position, field.length())));
        });
    }

    public void close() { activity.runOnUiThread(() -> finish(0)); }
}
