/**************************************************************************/
/*  GodotApp.java                                                         */
/**************************************************************************/
/*                         This file is part of:                          */
/*                             GODOT ENGINE                               */
/*                        https://godotengine.org                         */
/**************************************************************************/
/* Copyright (c) 2014-present Godot Engine contributors (see AUTHORS.md). */
/* Copyright (c) 2007-2014 Juan Linietsky, Ariel Manzur.                  */
/*                                                                        */
/* Permission is hereby granted, free of charge, to any person obtaining  */
/* a copy of this software and associated documentation files (the        */
/* "Software"), to deal in the Software without restriction, including    */
/* without limitation the rights to use, copy, modify, merge, publish,    */
/* distribute, sublicense, and/or sell copies of the Software, and to     */
/* permit persons to whom the Software is furnished to do so, subject to  */
/* the following conditions:                                              */
/*                                                                        */
/* The above copyright notice and this permission notice shall be         */
/* included in all copies or substantial portions of the Software.        */
/*                                                                        */
/* THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,        */
/* EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF     */
/* MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. */
/* IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY   */
/* CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT,   */
/* TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE      */
/* SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.                 */
/**************************************************************************/

package com.godot.game;

import org.godotengine.godot.Godot;
import org.godotengine.godot.GodotActivity;

import android.os.Bundle;
import android.os.Build;
import android.util.Log;
import android.view.Display;
import android.view.Surface;
import android.view.SurfaceHolder;
import android.view.SurfaceView;
import android.view.View;
import android.view.ViewGroup;
import android.view.Window;
import android.view.WindowManager;

import java.util.ArrayList;
import java.util.List;

import androidx.activity.EdgeToEdge;
import androidx.core.splashscreen.SplashScreen;

/**
 * Template activity for Godot Android builds.
 * Feel free to extend and modify this class for your custom logic.
 *
 * PVZGodotZP v1.1.8 local override (tools/android/GodotApp.java): request the highest refresh-rate
 * Display.Mode that matches the current physical resolution so Android's display layer does not
 * leave the foreground game at 60 Hz. Engine.MaxFps stays untouched and still caps the actual
 * frame rate at the in-game 30/60/120/240 setting.
 */
public class GodotApp extends GodotActivity {
	private static final String PERF_TAG = "PVZ_PERF";
	private static final String PERF_TEMPLATE = "PVZ_PERF_V118";
	private float preferredFrameRate = 0f;
	private final List<SurfaceView> hookedSurfaceViews = new ArrayList<>();

	private final Runnable updateWindowAppearance = () -> {
		Godot godot = getGodot();
		if (godot != null) {
			godot.enableImmersiveMode(godot.isInImmersiveMode(), true);
			godot.enableEdgeToEdge(godot.isInEdgeToEdgeMode(), true);
			godot.setSystemBarsAppearance();
		}
	};

	/**
	 * Android's WindowManager only switches the foreground app's display mode to a high refresh
	 * rate when the window asks for it (LayoutParams.preferredDisplayModeId / preferredRefreshRate,
	 * API 23+). Choose the fastest supported mode that has the same physical resolution as the
	 * current mode; minSdk is 24 so these fields are always available.
	 */
	private void applyPreferredDisplayMode(String reason) {
		try {
			Window window = getWindow();
			WindowManager wm = window.getWindowManager();
			Display display = wm.getDefaultDisplay();
			Display.Mode current = display.getMode();
			Display.Mode[] modes = display.getSupportedModes();
			if (current == null || modes == null || modes.length == 0) {
				Log.i(PERF_TAG, PERF_TEMPLATE + " no display modes available reason=" + reason);
				return;
			}
			int targetW = current.getPhysicalWidth();
			int targetH = current.getPhysicalHeight();
			Display.Mode best = null;
			for (Display.Mode mode : modes) {
				if (mode.getPhysicalWidth() != targetW || mode.getPhysicalHeight() != targetH) {
					continue;
				}
				if (best == null || mode.getRefreshRate() > best.getRefreshRate()) {
					best = mode;
				}
			}
			if (best == null) {
				// Some devices report the modes in the opposite orientation during transitions.
				for (Display.Mode mode : modes) {
					int mw = mode.getPhysicalWidth();
					int mh = mode.getPhysicalHeight();
					if (!((mw == targetW && mh == targetH) || (mw == targetH && mh == targetW))) {
						continue;
					}
					if (best == null || mode.getRefreshRate() > best.getRefreshRate()) {
						best = mode;
					}
				}
			}
			if (best == null) {
				Log.i(PERF_TAG, PERF_TEMPLATE + " no mode at current resolution=" + targetW + "x" + targetH + " reason=" + reason);
				return;
			}
			WindowManager.LayoutParams lp = window.getAttributes();
			lp.preferredDisplayModeId = best.getModeId();
			lp.preferredRefreshRate = best.getRefreshRate();
			window.setAttributes(lp);
			preferredFrameRate = best.getRefreshRate();
			applyFrameRateToSurfaceViews(best.getRefreshRate());
			Log.i(PERF_TAG, PERF_TEMPLATE + " reason=" + reason
					+ " currentModeId=" + current.getModeId()
					+ " currentRate=" + current.getRefreshRate()
					+ " resolution=" + targetW + "x" + targetH
					+ " selectedModeId=" + best.getModeId()
					+ " selectedRate=" + best.getRefreshRate()
					+ " surfaceFrameRateHint=" + (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R));
		} catch (Throwable t) {
			Log.w(PERF_TAG, PERF_TEMPLATE + " preferred display mode apply failed reason=" + reason, t);
		}
	}

	/**
	 * Android 11+ (API 30) selects the display refresh rate from the frame-rate vote of the
	 * app's Surface(s). Godot renders into a SurfaceView, whose Surface is separate from the
	 * window surface, so ask every SurfaceView surface for the chosen rate as well. This is a
	 * compatibility hint only; Engine.MaxFps still controls the real frame cap.
	 */
	private void applyFrameRateToSurfaceViews(float rate) {
		if (Build.VERSION.SDK_INT < Build.VERSION_CODES.R) {
			return;
		}
		try {
			View root = getWindow().getDecorView();
			hookAndApplySurfaceViews(root, rate);
		} catch (Throwable t) {
			Log.w(PERF_TAG, PERF_TEMPLATE + " surface frame-rate walk failed", t);
		}
	}

	private void hookAndApplySurfaceViews(View view, float rate) {
		if (view instanceof SurfaceView) {
			SurfaceView surfaceView = (SurfaceView) view;
			if (!hookedSurfaceViews.contains(surfaceView)) {
				hookedSurfaceViews.add(surfaceView);
				surfaceView.getHolder().addCallback(new SurfaceHolder.Callback() {
					@Override
					public void surfaceCreated(SurfaceHolder holder) {
						applySurfaceFrameRate(holder.getSurface(), preferredFrameRate, "surfaceCreated");
					}

					@Override
					public void surfaceChanged(SurfaceHolder holder, int format, int width, int height) {
						applySurfaceFrameRate(holder.getSurface(), preferredFrameRate, "surfaceChanged");
					}

					@Override
					public void surfaceDestroyed(SurfaceHolder holder) {
					}
				});
				Log.i(PERF_TAG, PERF_TEMPLATE + " hooked SurfaceView class=" + surfaceView.getClass().getName());
			}
			try {
				applySurfaceFrameRate(surfaceView.getHolder().getSurface(), rate, "walk");
			} catch (Throwable t) {
				Log.w(PERF_TAG, PERF_TEMPLATE + " SurfaceView frame-rate call failed", t);
			}
		} else if (view instanceof ViewGroup) {
			ViewGroup group = (ViewGroup) view;
			for (int i = 0; i < group.getChildCount(); i++) {
				hookAndApplySurfaceViews(group.getChildAt(i), rate);
			}
		}
	}

	private void applySurfaceFrameRate(Surface surface, float rate, String reason) {
		if (Build.VERSION.SDK_INT < Build.VERSION_CODES.R || surface == null || rate <= 0f) {
			return;
		}
		try {
			if (!surface.isValid()) {
				return;
			}
			if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
				surface.setFrameRate(rate, Surface.FRAME_RATE_COMPATIBILITY_FIXED_SOURCE);
				Log.i(PERF_TAG, PERF_TEMPLATE + " Surface.setFrameRate rate=" + rate + " compatibility=FIXED_SOURCE reason=" + reason);
			} else {
				surface.setFrameRate(rate, Surface.FRAME_RATE_COMPATIBILITY_DEFAULT);
				Log.i(PERF_TAG, PERF_TEMPLATE + " Surface.setFrameRate rate=" + rate + " compatibility=DEFAULT reason=" + reason);
			}
		} catch (Throwable t) {
			Log.w(PERF_TAG, PERF_TEMPLATE + " Surface.setFrameRate failed reason=" + reason, t);
		}
	}

	@Override
	public void onCreate(Bundle savedInstanceState) {
		SplashScreen splashScreen = SplashScreen.installSplashScreen(this);
		EdgeToEdge.enable(this);
		super.onCreate(savedInstanceState);
		applyPreferredDisplayMode("onCreate");

		Godot godot = getGodot();
		if (godot != null && godot.getDisableGodotSplash()) {
			splashScreen.setKeepOnScreenCondition(() -> godot.getRunStatus() != Godot.RunStatus.STARTED);
		}
	}

	@Override
	public void onResume() {
		super.onResume();
		applyPreferredDisplayMode("onResume");
		updateWindowAppearance.run();
	}

	@Override
	public void onWindowFocusChanged(boolean hasFocus) {
		super.onWindowFocusChanged(hasFocus);
		if (hasFocus) {
			applyPreferredDisplayMode("onWindowFocusChanged");
		}
	}

	@Override
	public void onGodotMainLoopStarted() {
		super.onGodotMainLoopStarted();
		runOnUiThread(() -> {
			applyPreferredDisplayMode("onGodotMainLoopStarted");
			updateWindowAppearance.run();
		});
	}

	@Override
	public void onGodotForceQuit(Godot instance) {
		if (!getPackageName().equals("com.godot.game.instrumented")) {
			// For instrumented builds, we disable force-quitting to allow the instrumented tests to complete
			// successfully, otherwise they fail when the process crashes.
			super.onGodotForceQuit(instance);
		}
	}

	@Override
	protected boolean isPiPEnabled() {
		return true;
	}
}
