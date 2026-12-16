package com.blackstarstudio.cannibalcafe;

import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Rect;
import androidx.annotation.Keep;

// Rasterize only the requested symbol with Android's own emoji fallback.
// TextCore can read the advance but return a zero-width glyph for COLRv1.
@Keep
public final class CafeEmoji {
    private CafeEmoji() {}

    public static int[] draw(String symbol, int size) {
        Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG | Paint.FILTER_BITMAP_FLAG);
        if (!paint.hasGlyph(symbol)) return null;
        paint.setTextSize(size);
        paint.setColor(0xFFFFFFFF);
        Rect bounds = new Rect();
        paint.getTextBounds(symbol, 0, symbol.length(), bounds);
        if (bounds.isEmpty()) return null;

        Bitmap tile = Bitmap.createBitmap(size, size, Bitmap.Config.ARGB_8888);
        try {
            Canvas canvas = new Canvas(tile);
            canvas.translate(size / 2f, size / 2f);
            float scale = (size - 4f) / Math.max(bounds.width(), bounds.height());
            canvas.scale(scale, -scale); // Unity's texture origin is the bottom-left.
            canvas.drawText(symbol, -bounds.exactCenterX(), -bounds.exactCenterY(), paint);
            int[] pixels = new int[size * size];
            tile.getPixels(pixels, 0, size, 0, 0, size, size);
            return pixels;
        } finally {
            tile.recycle();
        }
    }
}
