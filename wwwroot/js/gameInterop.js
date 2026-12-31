// JumpRunShoot - Canvas & Input Interop
window.gameInterop = {
    canvas: null,
    ctx: null,
    imageData: null,
    dotNetHelper: null,
    animFrameId: null,
    isRunning: false,
    currentTheme: "duke",

    getThemeTrack: function (themeName) {
        const name = (themeName || this.currentTheme || "").toLowerCase();
        if (name.endsWith(".wav")) {
            return name;
        }
        if (name.includes("underwater") || name.includes("ocean")) {
            return "audio/bgm_underwater.wav";
        }
        if (name.includes("nature")) {
            return "audio/bgm_nature.wav";
        }
        if (name.includes("forest") || name.includes("hunter")) {
            return "audio/bgm_forest.wav";
        }
        if (name.includes("space") || name.includes("invader")) {
            return "audio/bgm_space.wav";
        }
        if (name.includes("polar")) {
            return "audio/bgm_polar.wav";
        }
        return "audio/bgm_duke.wav";
    },

    setTheme: function (themeName) {
        this.currentTheme = (themeName || "").toLowerCase();
        if (this.bgm) {
            this.bgm.onThemeChanged(this.currentTheme);
        }
    },

    preventKeys: new Set([
        "ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight",
        "ControlLeft", "ControlRight", "AltLeft", "AltRight",
        "ShiftLeft", "ShiftRight", "Tab"
    ]),

    // Dual-source input tracking so Keyboard and Bluetooth/USB Arcade Stick work seamlessly in parallel
    cheatsEnabled: false,
    setCheatsEnabled: function (enabled) {
        this.cheatsEnabled = !!enabled;
    },
    keyboardHeldKeys: new Set(),
    gamepadHeldKeys: new Set(),
    gamepadConnected: false,
    gamepadPrevMeta: {
        select: false,
        selectComboUsed: false,
        start: false,
        left: false,
        right: false,
        up: false,
        a: false,
        b: false,
        y: false
    },

    setInputSourceKey: function (sourceSet, code, isDown) {
        const wasActive = this.keyboardHeldKeys.has(code) || this.gamepadHeldKeys.has(code);
        if (isDown) {
            sourceSet.add(code);
        } else {
            sourceSet.delete(code);
        }
        const isNowActive = this.keyboardHeldKeys.has(code) || this.gamepadHeldKeys.has(code);
        if (!wasActive && isNowActive && this.dotNetHelper) {
            this.dotNetHelper.invokeMethodAsync("OnKeyDown", code);
        } else if (wasActive && !isNowActive && this.dotNetHelper) {
            this.dotNetHelper.invokeMethodAsync("OnKeyUp", code);
        }
    },

    pulseKey: function (code) {
        if (!this.dotNetHelper) return;
        this.dotNetHelper.invokeMethodAsync("OnKeyDown", code);
        this.dotNetHelper.invokeMethodAsync("OnKeyUp", code);
    },

    init: function (canvasId, dotNetHelper) {
        this.canvas = document.getElementById(canvasId);
        if (!this.canvas) {
            console.error("Canvas element not found:", canvasId);
            return false;
        }

        this.ctx = this.canvas.getContext("2d", { alpha: false, desynchronized: true });
        this.ctx.imageSmoothingEnabled = false;
        this.ctx.webkitImageSmoothingEnabled = false;
        this.ctx.mozImageSmoothingEnabled = false;
        this.ctx.msImageSmoothingEnabled = false;
        this.imageData = this.ctx.createImageData(320, 200);
        this.dotNetHelper = dotNetHelper;

        this.keyboardHeldKeys.clear();
        this.gamepadHeldKeys.clear();
        this.setupKeyboard();
        this.setupGamepad();
        this.setupAudioTrigger();

        const self = this;
        this.canvas.addEventListener("pointerdown", function () {
            self.canvas.focus();
            self.audio.resume();
            if (self.dotNetHelper) {
                self.dotNetHelper.invokeMethodAsync("OnCanvasTap");
            }
        }, { passive: true });
        return true;
    },

    setupAudioTrigger: function () {
        const self = this;
        const unlockAudio = function () {
            self.audio.init();
            self.audio.resume();
            const sfxEnabled = self.getSfxEnabled();
            self.audio.setMuted(!sfxEnabled);
            window.removeEventListener("keydown", unlockAudio);
            window.removeEventListener("pointerdown", unlockAudio);
        };
        window.addEventListener("keydown", unlockAudio, { once: true, passive: true });
        window.addEventListener("pointerdown", unlockAudio, { once: true, passive: true });
    },

    setupKeyboard: function () {
        const self = this;

        const isFormField = function (el) {
            if (!el || !el.tagName) return false;
            const tag = el.tagName.toUpperCase();
            return tag === "INPUT" || tag === "SELECT" || tag === "TEXTAREA";
        };

        window.addEventListener("focusin", function (e) {
            if (isFormField(e.target) && self.dotNetHelper) {
                self.keyboardHeldKeys.clear();
                self.gamepadHeldKeys.clear();
                self.dotNetHelper.invokeMethodAsync("OnBlur");
            }
        });

        window.addEventListener("keydown", function (e) {
            self.audio.resume();
            if (isFormField(e.target) || isFormField(document.activeElement)) {
                return;
            }
            if (e.code === "KeyF" && !e.repeat && !e.ctrlKey && !e.altKey && !e.metaKey && !self.cheatsEnabled) {
                e.preventDefault();
                self.toggleFullscreen("gameCanvasWrapper");
                return;
            }
            if (self.preventKeys.has(e.code) || (e.altKey && !e.ctrlKey)) {
                e.preventDefault();
            }
            self.setInputSourceKey(self.keyboardHeldKeys, e.code, true);
        }, { passive: false });

        window.addEventListener("keyup", function (e) {
            if (isFormField(e.target) || isFormField(document.activeElement)) {
                return;
            }
            if (self.preventKeys.has(e.code)) {
                e.preventDefault();
            }
            self.setInputSourceKey(self.keyboardHeldKeys, e.code, false);
        }, { passive: false });

        window.addEventListener("blur", function () {
            self.keyboardHeldKeys.clear();
            self.gamepadHeldKeys.clear();
            if (self.dotNetHelper) {
                self.dotNetHelper.invokeMethodAsync("OnBlur");
            }
        });

        document.addEventListener("fullscreenchange", function () {
            if (self.dotNetHelper) {
                self.dotNetHelper.invokeMethodAsync("OnFullscreenChanged", !!(document.fullscreenElement || document.webkitFullscreenElement));
            }
        });
        document.addEventListener("webkitfullscreenchange", function () {
            if (self.dotNetHelper) {
                self.dotNetHelper.invokeMethodAsync("OnFullscreenChanged", !!(document.fullscreenElement || document.webkitFullscreenElement));
            }
        });
    },

    setupGamepad: function () {
        const self = this;
        window.addEventListener("gamepadconnected", function (e) {
            const name = (e && e.gamepad && e.gamepad.id) ? e.gamepad.id : "Arcade Stick";
            self.gamepadConnected = true;
            if (self.dotNetHelper) {
                self.dotNetHelper.invokeMethodAsync("OnGamepadConnectionChanged", true, name);
            }
        });

        window.addEventListener("gamepaddisconnected", function (e) {
            const pads = navigator.getGamepads ? navigator.getGamepads() : [];
            let anyLeft = false;
            for (let i = 0; i < pads.length; i++) {
                if (pads[i] && pads[i].connected) { anyLeft = true; break; }
            }
            if (!anyLeft) {
                self.gamepadConnected = false;
                self.releaseAllGamepadKeys();
                const name = (e && e.gamepad && e.gamepad.id) ? e.gamepad.id : "Arcade Stick";
                if (self.dotNetHelper) {
                    self.dotNetHelper.invokeMethodAsync("OnGamepadConnectionChanged", false, name);
                }
            }
        });
    },

    releaseAllGamepadKeys: function () {
        const keys = Array.from(this.gamepadHeldKeys);
        for (let i = 0; i < keys.length; i++) {
            this.setInputSourceKey(this.gamepadHeldKeys, keys[i], false);
        }
        this.gamepadPrevMeta.select = false;
        this.gamepadPrevMeta.selectComboUsed = false;
        this.gamepadPrevMeta.start = false;
        this.gamepadPrevMeta.left = false;
        this.gamepadPrevMeta.right = false;
        this.gamepadPrevMeta.up = false;
        this.gamepadPrevMeta.a = false;
        this.gamepadPrevMeta.b = false;
        this.gamepadPrevMeta.y = false;
    },

    pollGamepads: function () {
        if (!navigator.getGamepads || !this.dotNetHelper) return;

        // Do not steal input while actively typing into text fields (but allow gamepad to work even if Theme <select> was last tapped!)
        const activeEl = document.activeElement;
        if (activeEl && activeEl.tagName) {
            const tag = activeEl.tagName.toUpperCase();
            if (tag === "INPUT" || tag === "TEXTAREA") {
                if (this.gamepadHeldKeys.size > 0) this.releaseAllGamepadKeys();
                return;
            }
        }

        const pads = navigator.getGamepads();
        const connectedPads = [];
        for (let i = 0; i < pads.length; i++) {
            if (pads[i] && pads[i].connected) {
                connectedPads.push(pads[i]);
            }
        }

        if (connectedPads.length === 0) {
            if (this.gamepadHeldKeys.size > 0) this.releaseAllGamepadKeys();
            return;
        }

        if (!this.gamepadConnected) {
            this.gamepadConnected = true;
            this.dotNetHelper.invokeMethodAsync("OnGamepadConnectionChanged", true, connectedPads[0].id || "Arcade Stick");
        }

        // Merge inputs across ALL connected gamepad slots (fixes 2.4GHz USB dongle landing in pads[1] behind a stale/virtual pads[0]!)
        let up = false, down = false, left = false, right = false;
        let btnA = false, btnB = false, btnX = false, btnY = false, btnSelect = false, btnStart = false;
        const deadzone = 0.35;

        for (let p = 0; p < connectedPads.length; p++) {
            const gp = connectedPads[p];
            const isBtn = function (idx) {
                return !!(gp.buttons && gp.buttons[idx] && (gp.buttons[idx].pressed || gp.buttons[idx].value > 0.5));
            };

            if (isBtn(12)) up = true;
            if (isBtn(13)) down = true;
            if (isBtn(14)) left = true;
            if (isBtn(15)) right = true;

            if (gp.axes && gp.axes.length >= 2) {
                if (gp.axes[0] < -deadzone) left = true;
                if (gp.axes[0] > deadzone) right = true;
                if (gp.axes[1] < -deadzone) up = true;
                if (gp.axes[1] > deadzone) down = true;
            }

            if (gp.mapping !== "standard" && gp.axes && gp.axes.length >= 10) {
                const hat = gp.axes[9];
                if (Math.abs(hat) <= 1.05) {
                    const step = Math.round((hat + 1.0) * 3.5);
                    if (step === 7 || step === 0 || step === 1) up = true;
                    if (step === 1 || step === 2 || step === 3) right = true;
                    if (step === 3 || step === 4 || step === 5) down = true;
                    if (step === 5 || step === 6 || step === 7) left = true;
                }
            }

            if (isBtn(0)) btnA = true;
            if (isBtn(1)) btnB = true;
            if (isBtn(2)) btnX = true;
            if (isBtn(3)) btnY = true;
            if (isBtn(8)) btnSelect = true;
            if (isBtn(9)) btnStart = true;
        }

        // If a <select> dropdown still had focus (common on tablets), blur it automatically on first stick/button press
        if ((up || down || left || right || btnA || btnB || btnX || btnY || btnSelect || btnStart) &&
            activeEl && activeEl.tagName && activeEl.tagName.toUpperCase() === "SELECT") {
            activeEl.blur();
            if (this.canvas) this.canvas.focus();
        }

        // Unlock Web Audio automatically on first stick or button interaction
        if (up || down || left || right || btnA || btnB || btnX || btnY || btnSelect || btnStart) {
            if (!this.audio.ctx) {
                this.audio.init();
                this.audio.setMuted(!this.getSfxEnabled());
            }
            this.audio.resume();
        }

        const prev = this.gamepadPrevMeta;

        // 3. Host Party Combos while holding Select (so kids can't trigger them accidentally):
        //    Select + Left/Right = Switch Theme, Select + Up = Random Seed, Select + B = Toggle SFX, Select + Y = Toggle Music
        if (btnSelect) {
            if (right && !prev.right) {
                prev.selectComboUsed = true;
                this.dotNetHelper.invokeMethodAsync("OnGamepadCommand", "theme_next");
            } else if (left && !prev.left) {
                prev.selectComboUsed = true;
                this.dotNetHelper.invokeMethodAsync("OnGamepadCommand", "theme_prev");
            } else if (up && !prev.up) {
                prev.selectComboUsed = true;
                this.dotNetHelper.invokeMethodAsync("OnGamepadCommand", "random_seed");
            } else if (btnB && !prev.b) {
                prev.selectComboUsed = true;
                this.dotNetHelper.invokeMethodAsync("OnGamepadCommand", "toggle_sfx");
            } else if (btnY && !prev.y) {
                prev.selectComboUsed = true;
                this.dotNetHelper.invokeMethodAsync("OnGamepadCommand", "toggle_music");
            } else if (btnA && !prev.a) {
                prev.selectComboUsed = true;
                this.pulseKey("KeyZ");
            }

            // Suppress gameplay movement/actions while holding Select for a host combo
            this.setInputSourceKey(this.gamepadHeldKeys, "ArrowLeft", false);
            this.setInputSourceKey(this.gamepadHeldKeys, "ArrowRight", false);
            this.setInputSourceKey(this.gamepadHeldKeys, "ArrowUp", false);
            this.setInputSourceKey(this.gamepadHeldKeys, "ArrowDown", false);
            this.setInputSourceKey(this.gamepadHeldKeys, "ControlLeft", false);
            this.setInputSourceKey(this.gamepadHeldKeys, "AltLeft", false);
            this.setInputSourceKey(this.gamepadHeldKeys, "ShiftLeft", false);
            this.setInputSourceKey(this.gamepadHeldKeys, "Tab", false);
        } else {
            // Clean tap on Select (released without pressing any host combo) toggles Mini-Map
            if (prev.select && !prev.selectComboUsed) {
                this.pulseKey("Tab");
            }
            prev.selectComboUsed = false;

            // Normal gameplay mapping merged cleanly in parallel with keyboard
            this.setInputSourceKey(this.gamepadHeldKeys, "ArrowLeft", left);
            this.setInputSourceKey(this.gamepadHeldKeys, "ArrowRight", right);
            this.setInputSourceKey(this.gamepadHeldKeys, "ArrowUp", up);
            this.setInputSourceKey(this.gamepadHeldKeys, "ArrowDown", down);
            this.setInputSourceKey(this.gamepadHeldKeys, "ControlLeft", btnA);
            this.setInputSourceKey(this.gamepadHeldKeys, "AltLeft", btnB);
            this.setInputSourceKey(this.gamepadHeldKeys, "ShiftLeft", btnX);
            this.setInputSourceKey(this.gamepadHeldKeys, "Tab", btnY);
        }

        // Start button (rising edge): context-smart Pause / Resume / Respawn / Continue
        if (btnStart && !prev.start) {
            this.dotNetHelper.invokeMethodAsync("OnGamepadCommand", "start");
        }

        prev.select = btnSelect;
        prev.start = btnStart;
        prev.left = left;
        prev.right = right;
        prev.up = up;
        prev.a = btnA;
        prev.b = btnB;
        prev.y = btnY;
    },

    toggleFullscreen: function (elementId) {
        const el = elementId ? document.getElementById(elementId) : (this.canvas ? this.canvas.parentElement : document.documentElement);
        if (!document.fullscreenElement && !document.webkitFullscreenElement) {
            if (el && el.requestFullscreen) {
                el.requestFullscreen().catch(err => console.warn("Fullscreen request error:", err));
            } else if (el && el.webkitRequestFullscreen) {
                el.webkitRequestFullscreen();
            }
        } else {
            if (document.exitFullscreen) {
                document.exitFullscreen().catch(err => console.warn("Exit fullscreen error:", err));
            } else if (document.webkitExitFullscreen) {
                document.webkitExitFullscreen();
            }
        }
    },

    isFullscreen: function () {
        return !!(document.fullscreenElement || document.webkitFullscreenElement);
    },

    getSavedScaleMode: function () {
        return localStorage.getItem("jrs_scale_mode") || "fit";
    },

    setSavedScaleMode: function (mode) {
        if (mode) {
            localStorage.setItem("jrs_scale_mode", mode);
        }
    },

    startLoop: function () {
        if (this.isRunning) return;
        this.isRunning = true;
        const self = this;

        function loop(timestamp) {
            if (!self.isRunning) return;
            self.pollGamepads();
            if (self.dotNetHelper) {
                self.dotNetHelper.invokeMethodAsync("OnAnimationFrame", timestamp);
            }
            self.animFrameId = requestAnimationFrame(loop);
        }

        this.animFrameId = requestAnimationFrame(loop);
    },

    stopLoop: function () {
        this.isRunning = false;
        if (this.animFrameId) {
            cancelAnimationFrame(this.animFrameId);
            this.animFrameId = null;
        }
    },

    renderFrame: function (pixelBytes, audioFlags) {
        if (this.ctx && this.imageData) {
            this.imageData.data.set(pixelBytes);
            this.ctx.putImageData(this.imageData, 0, 0);
        }
        if (audioFlags) {
            this.audio.dispatchFlags(audioFlags);
        }
    },

    focusCanvas: function () {
        if (this.canvas) {
            this.canvas.focus();
        }
    },

    getPlayerName: function () {
        return localStorage.getItem("jrs_player_name") || "Unknown";
    },

    setPlayerName: function (name) {
        localStorage.setItem("jrs_player_name", name || "Unknown");
    },

    getLastSeed: function () {
        return localStorage.getItem("jrs_last_seed") || "";
    },

    setLastSeed: function (seed) {
        if (seed && typeof seed === "string") {
            const clean = seed.trim();
            if (clean.length > 0) {
                localStorage.setItem("jrs_last_seed", clean);
            }
        }
    },

    getLastTheme: function () {
        return localStorage.getItem("jrs_last_theme") || "";
    },

    setLastTheme: function (themeSlug) {
        if (themeSlug && typeof themeSlug === "string") {
            const clean = themeSlug.trim().toLowerCase();
            if (clean.length > 0) {
                localStorage.setItem("jrs_last_theme", clean);
            }
        }
    },

    getStageProgress: function (themeSlug) {
        try {
            const key = (themeSlug || "").trim().toLowerCase();
            const raw = localStorage.getItem("jrs_stage_progress");
            if (!raw || !key) return { stage: 1, score: 0 };
            const map = JSON.parse(raw);
            const entry = map && map[key];
            if (!entry) return { stage: 1, score: 0 };
            return {
                stage: Math.max(1, parseInt(entry.stage, 10) || 1),
                score: Math.max(0, parseInt(entry.score, 10) || 0)
            };
        } catch {
            return { stage: 1, score: 0 };
        }
    },

    saveStageProgress: function (themeSlug, stage, score) {
        try {
            const key = (themeSlug || "").trim().toLowerCase();
            if (!key) return;
            const raw = localStorage.getItem("jrs_stage_progress");
            const map = raw ? JSON.parse(raw) : {};
            map[key] = {
                stage: Math.max(1, parseInt(stage, 10) || 1),
                score: Math.max(0, parseInt(score, 10) || 0)
            };
            localStorage.setItem("jrs_stage_progress", JSON.stringify(map));
        } catch { }
    },

    clearStageProgress: function (themeSlug) {
        try {
            const key = (themeSlug || "").trim().toLowerCase();
            if (!key) return;
            const raw = localStorage.getItem("jrs_stage_progress");
            if (!raw) return;
            const map = JSON.parse(raw);
            if (map && key in map) {
                delete map[key];
                localStorage.setItem("jrs_stage_progress", JSON.stringify(map));
            }
        } catch { }
    },

    updateUrlParams: function (seed, themeSlug) {
        try {
            const url = new URL(window.location.href);
            if (seed && typeof seed === "string" && seed.trim().length > 0) {
                url.searchParams.set("seed", seed.trim());
            }
            if (themeSlug && typeof themeSlug === "string" && themeSlug.trim().length > 0) {
                url.searchParams.set("theme", themeSlug.trim().toLowerCase());
            }
            window.history.replaceState(null, "", url.toString());
        } catch (e) { }
    },

    getSfxEnabled: function () {
        const val = localStorage.getItem("jrs_sfx_enabled");
        if (val === null) return true;
        return val === "true";
    },

    setSfxEnabled: function (enabled) {
        localStorage.setItem("jrs_sfx_enabled", enabled ? "true" : "false");
        this.audio.setMuted(!enabled);
    },

    getHighScores: function () {
        try {
            const raw = localStorage.getItem("jrs_high_scores");
            return raw ? JSON.parse(raw) : [];
        } catch {
            return [];
        }
    },

    saveHighScore: function (name, score, seed) {
        if (!score || score <= 0) return { rank: 0, isNewHigh: false, scores: this.getHighScores() };
        try {
            let scores = this.getHighScores();
            const dateStr = new Date().toISOString().slice(0, 10);
            const entry = {
                name: (name || "Unknown").trim().toUpperCase().slice(0, 12),
                score: parseInt(score, 10),
                seed: (seed || "FOO").trim().toUpperCase(),
                date: dateStr
            };
            scores.push(entry);
            scores.sort((a, b) => b.score - a.score);
            const rankIndex = scores.indexOf(entry);
            scores = scores.slice(0, 10);
            localStorage.setItem("jrs_high_scores", JSON.stringify(scores));
            if (seed) {
                this.setLastSeed(seed);
            }
            return {
                rank: rankIndex + 1,
                isNewHigh: rankIndex === 0,
                scores: scores
            };
        } catch (e) {
            console.error("Failed to save high score:", e);
            return { rank: 0, isNewHigh: false, scores: [] };
        }
    },

    clearHighScores: function () {
        localStorage.removeItem("jrs_high_scores");
        return [];
    },

    bgm: {
        audio: null,
        isPlaying: false,
        isMuted: true,
        currentTrack: "",
        init: function () {
            if (!this.audio) {
                const track = window.gameInterop.getThemeTrack();
                this.audio = new Audio(track);
                this.audio.loop = true;
                this.audio.volume = 0.35;
                this.currentTrack = track;
            }
        },
        onThemeChanged: function (themeName) {
            const nextTrack = window.gameInterop.getThemeTrack(themeName);
            if (this.currentTrack === nextTrack) return;
            this.currentTrack = nextTrack;
            if (this.audio) {
                const wasPlaying = this.isPlaying && !this.isMuted;
                this.audio.pause();
                this.audio.src = nextTrack;
                this.audio.load();
                if (wasPlaying) {
                    this.audio.play().catch(() => {});
                }
            }
        },
        toggle: function () {
            this.init();
            this.isMuted = !this.isMuted;
            if (!this.isMuted) {
                this.audio.play().catch(() => {});
                this.isPlaying = true;
            } else {
                this.audio.pause();
                this.isPlaying = false;
            }
            return !this.isMuted;
        },
        setMuted: function (muted) {
            this.init();
            this.isMuted = muted;
            if (!this.isMuted) {
                this.audio.play().catch(() => {});
                this.isPlaying = true;
            } else {
                this.audio.pause();
                this.isPlaying = false;
            }
            return !this.isMuted;
        },
        pause: function () {
            if (this.audio) this.audio.pause();
        },
        resume: function () {
            if (this.audio && !this.isMuted && this.isPlaying) {
                this.audio.play().catch(() => {});
            }
        }
    },

    // Web Audio API Retro Sound Effects Synthesizer (Zero asset download latency)
    audio: {
        ctx: null,
        masterGain: null,
        noiseBuffer: null,
        isMuted: false,

        init: function () {
            if (this.ctx) return;
            const AudioCtx = window.AudioContext || window.webkitAudioContext;
            if (!AudioCtx) return;

            this.ctx = new AudioCtx();
            this.masterGain = this.ctx.createGain();
            const sfxEnabled = window.gameInterop ? window.gameInterop.getSfxEnabled() : true;
            this.isMuted = !sfxEnabled;
            this.masterGain.gain.setValueAtTime(this.isMuted ? 0 : 0.35, this.ctx.currentTime);
            this.masterGain.connect(this.ctx.destination);

            // Pre-generate 1-second white noise buffer for crunchy explosions
            const bufferSize = this.ctx.sampleRate;
            this.noiseBuffer = this.ctx.createBuffer(1, bufferSize, this.ctx.sampleRate);
            const data = this.noiseBuffer.getChannelData(0);
            for (let i = 0; i < bufferSize; i++) {
                data[i] = Math.random() * 2 - 1;
            }
        },

        toggle: function () {
            this.init();
            this.isMuted = !this.isMuted;
            if (this.masterGain && this.ctx) {
                this.masterGain.gain.setValueAtTime(this.isMuted ? 0 : 0.35, this.ctx.currentTime);
            }
            try {
                localStorage.setItem("jrs_sfx_enabled", (!this.isMuted).toString());
            } catch (e) {}
            return !this.isMuted;
        },

        setMuted: function (muted) {
            this.init();
            this.isMuted = muted;
            if (this.masterGain && this.ctx) {
                this.masterGain.gain.setValueAtTime(muted ? 0 : 0.35, this.ctx.currentTime);
            }
            try {
                localStorage.setItem("jrs_sfx_enabled", (!muted).toString());
            } catch (e) {}
            return !this.isMuted;
        },

        resume: function () {
            if (this.ctx && this.ctx.state === "suspended") {
                this.ctx.resume();
            }
        },

        isDukeTheme: function () {
            const t = (window.gameInterop && window.gameInterop.currentTheme) ? window.gameInterop.currentTheme.toLowerCase() : "duke";
            return !t || t.includes("duke") || t.includes("classic");
        },

        // Player Blaster Shoot: revamped punchy 1991 Sound Blaster laser-crack for Duke
        playPlayerShoot: function () {
            if (!this.ctx) return;
            this.resume();
            const now = this.ctx.currentTime;

            if (window.gameInterop && (window.gameInterop.currentTheme.includes("underwater") || window.gameInterop.currentTheme.includes("ocean"))) {
                // Aquatic Speargun Bubble Harpoon: deep pneumatic pop + high bubble chirps
                const osc = this.ctx.createOscillator();
                const gain = this.ctx.createGain();
                osc.type = "sine";
                osc.frequency.setValueAtTime(560, now);
                osc.frequency.exponentialRampToValueAtTime(140, now + 0.11);
                gain.gain.setValueAtTime(0.28, now);
                gain.gain.exponentialRampToValueAtTime(0.001, now + 0.11);
                osc.connect(gain);
                gain.connect(this.masterGain);
                osc.start(now);
                osc.stop(now + 0.11);
                return;
            }

            if (window.gameInterop && window.gameInterop.currentTheme.includes("forest")) {
                // Forest Ranger Longbow: crisp bowstring twang + airy arrow whoosh
                const twang = this.ctx.createOscillator();
                const tg = this.ctx.createGain();
                twang.type = "triangle";
                twang.frequency.setValueAtTime(360, now);
                twang.frequency.exponentialRampToValueAtTime(125, now + 0.09);
                tg.gain.setValueAtTime(0.28, now);
                tg.gain.exponentialRampToValueAtTime(0.001, now + 0.09);
                twang.connect(tg);
                tg.connect(this.masterGain);
                twang.start(now);
                twang.stop(now + 0.09);

                if (this.noiseBuffer) {
                    const whoosh = this.ctx.createBufferSource();
                    whoosh.buffer = this.noiseBuffer;
                    const bp = this.ctx.createBiquadFilter();
                    bp.type = "bandpass";
                    bp.frequency.setValueAtTime(2100, now);
                    bp.frequency.exponentialRampToValueAtTime(850, now + 0.07);
                    const wg = this.ctx.createGain();
                    wg.gain.setValueAtTime(0.14, now);
                    wg.gain.exponentialRampToValueAtTime(0.001, now + 0.07);
                    whoosh.connect(bp);
                    bp.connect(wg);
                    wg.connect(this.masterGain);
                    whoosh.start(now);
                    whoosh.stop(now + 0.07);
                }
                return;
            }

            if (window.gameInterop && window.gameInterop.currentTheme.includes("space")) {
                // Space Starfighter Twin-Laser: bright retro arcade FM pew-chirp
                const osc = this.ctx.createOscillator();
                const gain = this.ctx.createGain();
                osc.type = "square";
                osc.frequency.setValueAtTime(1560, now);
                osc.frequency.exponentialRampToValueAtTime(320, now + 0.075);
                gain.gain.setValueAtTime(0.20, now);
                gain.gain.exponentialRampToValueAtTime(0.001, now + 0.075);
                osc.connect(gain);
                gain.connect(this.masterGain);
                osc.start(now);
                osc.stop(now + 0.075);
                return;
            }

            if (this.isDukeTheme()) {
                // Punchy DOS/Sound Blaster Plasma Pistol: crisp FM laser sweep + micro crack transient
                const osc = this.ctx.createOscillator();
                const gain = this.ctx.createGain();
                osc.type = "sawtooth";
                osc.frequency.setValueAtTime(1280, now);
                osc.frequency.exponentialRampToValueAtTime(190, now + 0.085);
                gain.gain.setValueAtTime(0.24, now);
                gain.gain.exponentialRampToValueAtTime(0.001, now + 0.085);
                osc.connect(gain);
                gain.connect(this.masterGain);
                osc.start(now);
                osc.stop(now + 0.085);

                if (this.noiseBuffer) {
                    const n = this.ctx.createBufferSource();
                    n.buffer = this.noiseBuffer;
                    const hp = this.ctx.createBiquadFilter();
                    hp.type = "bandpass";
                    hp.frequency.setValueAtTime(2400, now);
                    const ng = this.ctx.createGain();
                    ng.gain.setValueAtTime(0.18, now);
                    ng.gain.exponentialRampToValueAtTime(0.001, now + 0.032);
                    n.connect(hp);
                    hp.connect(ng);
                    ng.connect(this.masterGain);
                    n.start(now);
                    n.stop(now + 0.032);
                }
                return;
            }

            const osc = this.ctx.createOscillator();
            const gain = this.ctx.createGain();

            osc.type = "square";
            osc.frequency.setValueAtTime(880, now);
            osc.frequency.exponentialRampToValueAtTime(220, now + 0.08);

            gain.gain.setValueAtTime(0.25, now);
            gain.gain.exponentialRampToValueAtTime(0.001, now + 0.08);

            osc.connect(gain);
            gain.connect(this.masterGain);

            osc.start(now);
            osc.stop(now + 0.08);
        },

        // Player Footstep: crisp metallic steel-catwalk boot tap for Duke
        // rateMultiplier: 1.0 for walking, 1.4 for running (accelerated cadence & higher pitch)
        playStep: function (rateMultiplier) {
            if (!this.ctx) return;
            this.resume();
            const now = this.ctx.currentTime;
            const mult = rateMultiplier || 1.0;

            if (window.gameInterop && (window.gameInterop.currentTheme.includes("underwater") || window.gameInterop.currentTheme.includes("ocean"))) {
                // Gentle submerged water flutter / bubble blip
                const osc = this.ctx.createOscillator();
                const gain = this.ctx.createGain();
                osc.type = "sine";
                const baseFreq = 300 * mult;
                osc.frequency.setValueAtTime(baseFreq, now);
                osc.frequency.exponentialRampToValueAtTime(baseFreq * 0.7, now + 0.04);
                gain.gain.setValueAtTime(0.08, now);
                gain.gain.exponentialRampToValueAtTime(0.001, now + 0.04);
                osc.connect(gain);
                gain.connect(this.masterGain);
                osc.start(now);
                osc.stop(now + 0.04);
                return;
            }

            if (window.gameInterop && window.gameInterop.currentTheme.includes("space")) {
                // Subtle starfighter thruster hum pulse
                const thr = this.ctx.createOscillator();
                const thg = this.ctx.createGain();
                thr.type = "sine";
                thr.frequency.setValueAtTime(120 * mult, now);
                thr.frequency.exponentialRampToValueAtTime(85 * mult, now + 0.04);
                thg.gain.setValueAtTime(0.06, now);
                thg.gain.exponentialRampToValueAtTime(0.001, now + 0.04);
                thr.connect(thg);
                thg.connect(this.masterGain);
                thr.start(now);
                thr.stop(now + 0.04);
                return;
            }

            if (this.isDukeTheme()) {
                // Metallic steel boot clink + low sole thud
                const thud = this.ctx.createOscillator();
                const tg = this.ctx.createGain();
                thud.type = "triangle";
                thud.frequency.setValueAtTime(145 * mult, now);
                thud.frequency.exponentialRampToValueAtTime(52 * mult, now + 0.036);
                tg.gain.setValueAtTime(0.14, now);
                tg.gain.exponentialRampToValueAtTime(0.001, now + 0.036);
                thud.connect(tg);
                tg.connect(this.masterGain);
                thud.start(now);
                thud.stop(now + 0.036);

                if (this.noiseBuffer) {
                    const clink = this.ctx.createBufferSource();
                    clink.buffer = this.noiseBuffer;
                    const bp = this.ctx.createBiquadFilter();
                    bp.type = "bandpass";
                    bp.frequency.setValueAtTime(1900 * mult, now);
                    const cg = this.ctx.createGain();
                    cg.gain.setValueAtTime(0.07, now);
                    cg.gain.exponentialRampToValueAtTime(0.001, now + 0.022);
                    clink.connect(bp);
                    bp.connect(cg);
                    cg.connect(this.masterGain);
                    clink.start(now);
                    clink.stop(now + 0.022);
                }
                return;
            }

            const osc = this.ctx.createOscillator();
            const gain = this.ctx.createGain();

            osc.type = "triangle";
            const baseFreq = 160 * mult;
            const endFreq = 60 * mult;
            const dur = 0.04 / mult;

            osc.frequency.setValueAtTime(baseFreq, now);
            osc.frequency.exponentialRampToValueAtTime(endFreq, now + dur);

            gain.gain.setValueAtTime(0.15, now);
            gain.gain.exponentialRampToValueAtTime(0.001, now + dur);

            osc.connect(gain);
            gain.connect(this.masterGain);

            osc.start(now);
            osc.stop(now + dur);
        },

        // Player Jump: springy ascending retro tone sweep (160Hz -> 480Hz over 0.12s)
        playPlayerJump: function () {
            if (!this.ctx) return;
            this.resume();
            const now = this.ctx.currentTime;

            if (window.gameInterop && (window.gameInterop.currentTheme.includes("underwater") || window.gameInterop.currentTheme.includes("ocean"))) {
                // Hydro-jet flipper kick / water swoosh
                const osc = this.ctx.createOscillator();
                const gain = this.ctx.createGain();
                osc.type = "triangle";
                osc.frequency.setValueAtTime(180, now);
                osc.frequency.exponentialRampToValueAtTime(320, now + 0.14);
                gain.gain.setValueAtTime(0.20, now);
                gain.gain.exponentialRampToValueAtTime(0.001, now + 0.14);
                osc.connect(gain);
                gain.connect(this.masterGain);
                osc.start(now);
                osc.stop(now + 0.14);
                return;
            }

            const osc = this.ctx.createOscillator();
            const gain = this.ctx.createGain();

            osc.type = "square";
            osc.frequency.setValueAtTime(160, now);
            osc.frequency.exponentialRampToValueAtTime(480, now + 0.12);

            gain.gain.setValueAtTime(0.22, now);
            gain.gain.exponentialRampToValueAtTime(0.001, now + 0.12);

            osc.connect(gain);
            gain.connect(this.masterGain);

            osc.start(now);
            osc.stop(now + 0.12);
        },

        // Monster Shoot: robotic descending sawtooth zap (420Hz -> 140Hz over 0.10s)
        playMonsterShoot: function () {
            if (!this.ctx) return;
            this.resume();
            const now = this.ctx.currentTime;

            if (window.gameInterop && (window.gameInterop.currentTheme.includes("underwater") || window.gameInterop.currentTheme.includes("ocean"))) {
                // Bio-electric aquatic pulse
                const osc = this.ctx.createOscillator();
                const gain = this.ctx.createGain();
                osc.type = "sine";
                osc.frequency.setValueAtTime(360, now);
                osc.frequency.exponentialRampToValueAtTime(110, now + 0.12);
                gain.gain.setValueAtTime(0.22, now);
                gain.gain.exponentialRampToValueAtTime(0.001, now + 0.12);
                osc.connect(gain);
                gain.connect(this.masterGain);
                osc.start(now);
                osc.stop(now + 0.12);
                return;
            }

            const osc = this.ctx.createOscillator();
            const gain = this.ctx.createGain();

            osc.type = "sawtooth";
            osc.frequency.setValueAtTime(420, now);
            osc.frequency.exponentialRampToValueAtTime(140, now + 0.10);

            gain.gain.setValueAtTime(0.20, now);
            gain.gain.exponentialRampToValueAtTime(0.001, now + 0.10);

            osc.connect(gain);
            gain.connect(this.masterGain);

            osc.start(now);
            osc.stop(now + 0.10);
        },

        // Monster Die: crunchy retro explosion (filtered noise burst + descending pitch thump)
        playMonsterDie: function () {
            if (!this.ctx) return;
            this.resume();
            const now = this.ctx.currentTime;

            if (window.gameInterop && (window.gameInterop.currentTheme.includes("underwater") || window.gameInterop.currentTheme.includes("ocean"))) {
                // Muffled depth charge rumble / underwater bubble burst
                const osc = this.ctx.createOscillator();
                const oscGain = this.ctx.createGain();
                osc.type = "triangle";
                osc.frequency.setValueAtTime(130, now);
                osc.frequency.exponentialRampToValueAtTime(30, now + 0.22);
                oscGain.gain.setValueAtTime(0.30, now);
                oscGain.gain.exponentialRampToValueAtTime(0.001, now + 0.22);
                osc.connect(oscGain);
                oscGain.connect(this.masterGain);
                osc.start(now);
                osc.stop(now + 0.22);
                return;
            }

            // 1. Filtered noise burst
            if (this.noiseBuffer) {
                const noise = this.ctx.createBufferSource();
                noise.buffer = this.noiseBuffer;
                const filter = this.ctx.createBiquadFilter();
                filter.type = "lowpass";
                filter.frequency.setValueAtTime(1200, now);
                filter.frequency.exponentialRampToValueAtTime(200, now + 0.18);

                const noiseGain = this.ctx.createGain();
                noiseGain.gain.setValueAtTime(0.35, now);
                noiseGain.gain.exponentialRampToValueAtTime(0.001, now + 0.18);

                noise.connect(filter);
                filter.connect(noiseGain);
                noiseGain.connect(this.masterGain);

                noise.start(now);
                noise.stop(now + 0.18);
            }

            // 2. Low-frequency punch
            const osc = this.ctx.createOscillator();
            const oscGain = this.ctx.createGain();
            osc.type = "square";
            osc.frequency.setValueAtTime(180, now);
            osc.frequency.exponentialRampToValueAtTime(35, now + 0.16);

            oscGain.gain.setValueAtTime(0.25, now);
            oscGain.gain.exponentialRampToValueAtTime(0.001, now + 0.16);

            osc.connect(oscGain);
            oscGain.connect(this.masterGain);

            osc.start(now);
            osc.stop(now + 0.16);
        },

        // Dedicated theme- and monster-specific death sound synthesis (5 monster types x 3 themes)
        playMonsterTypeDie: function (type) {
            if (!this.ctx) return;
            this.resume();
            const now = this.ctx.currentTime;
            const theme = (window.gameInterop && window.gameInterop.currentTheme) || "";

            if (theme.includes("space") || theme.includes("invader")) {
                this.playSpaceMonsterDie(type, now);
            } else if (theme.includes("underwater") || theme.includes("ocean")) {
                this.playUnderwaterMonsterDie(type, now);
            } else if (theme.includes("polar")) {
                this.playPolarMonsterDie(type, now);
            } else if (theme.includes("nature")) {
                this.playNatureMonsterDie(type, now);
            } else if (theme.includes("forest") || theme.includes("hunter")) {
                this.playForestMonsterDie(type, now);
            } else {
                this.playDukeMonsterDie(type, now);
            }
        },

        // Polar Adventure Theme: crisp frosty icicle shatter, snow crunch & glacial boom
        playPolarMonsterDie: function (type, now) {
            const pitch = type === 4 ? 220 : (type === 2 ? 1100 : (type === 1 ? 820 : 620));
            const dur = type === 4 ? 0.36 : 0.16;
            const osc = this.ctx.createOscillator();
            const gain = this.ctx.createGain();
            osc.type = type === 4 ? "triangle" : "sine";
            osc.frequency.setValueAtTime(pitch, now);
            osc.frequency.exponentialRampToValueAtTime(Math.max(45, pitch * 0.25), now + dur);
            gain.gain.setValueAtTime(0.26, now);
            gain.gain.exponentialRampToValueAtTime(0.001, now + dur);
            osc.connect(gain);
            gain.connect(this.masterGain);
            osc.start(now);
            osc.stop(now + dur);

            // High sparkling ice-crystal crunch
            if (this.noiseBuffer) {
                const noise = this.ctx.createBufferSource();
                noise.buffer = this.noiseBuffer;
                const filter = this.ctx.createBiquadFilter();
                filter.type = "highpass";
                filter.frequency.setValueAtTime(type === 4 ? 900 : 2400, now);
                const nGain = this.ctx.createGain();
                nGain.gain.setValueAtTime(0.20, now);
                nGain.gain.exponentialRampToValueAtTime(0.001, now + dur);
                noise.connect(filter);
                filter.connect(nGain);
                nGain.connect(this.masterGain);
                noise.start(now);
                noise.stop(now + dur);
            }
        },

        // Nature Garden Theme: playful woodland pop, chirpy flutter & beetle shell snap
        playNatureMonsterDie: function (type, now) {
            const osc = this.ctx.createOscillator();
            const gain = this.ctx.createGain();
            osc.type = type === 4 ? "sawtooth" : "triangle";
            const startF = type === 1 ? 980 : (type === 4 ? 260 : 520);
            const endF = type === 1 ? 340 : (type === 4 ? 75 : 180);
            const dur = type === 4 ? 0.30 : 0.14;
            osc.frequency.setValueAtTime(startF, now);
            osc.frequency.exponentialRampToValueAtTime(endF, now + dur);
            gain.gain.setValueAtTime(0.24, now);
            gain.gain.exponentialRampToValueAtTime(0.001, now + dur);
            osc.connect(gain);
            gain.connect(this.masterGain);
            osc.start(now);
            osc.stop(now + dur);

            // Leafy rustle pop
            if (this.noiseBuffer) {
                const noise = this.ctx.createBufferSource();
                noise.buffer = this.noiseBuffer;
                const filter = this.ctx.createBiquadFilter();
                filter.type = "bandpass";
                filter.frequency.setValueAtTime(1400, now);
                filter.Q.setValueAtTime(1.8, now);
                const nGain = this.ctx.createGain();
                nGain.gain.setValueAtTime(0.16, now);
                nGain.gain.exponentialRampToValueAtTime(0.001, now + 0.12);
                noise.connect(filter);
                filter.connect(nGain);
                nGain.connect(this.masterGain);
                noise.start(now);
                noise.stop(now + 0.12);
            }
        },

        playSpaceMonsterDie: function (type, now) {
            switch (type) {
                case 0: { // Alien Scout Saucer / Crab: Classic 8-bit descending arcade pop & zap
                    const osc = this.ctx.createOscillator();
                    const gain = this.ctx.createGain();
                    osc.type = "square";
                    osc.frequency.setValueAtTime(960, now);
                    osc.frequency.exponentialRampToValueAtTime(110, now + 0.10);
                    gain.gain.setValueAtTime(0.24, now);
                    gain.gain.exponentialRampToValueAtTime(0.001, now + 0.10);
                    osc.connect(gain);
                    gain.connect(this.masterGain);
                    osc.start(now);
                    osc.stop(now + 0.10);

                    const noise = this.createNoiseBuffer(0.06);
                    if (noise) {
                        const filter = this.ctx.createBiquadFilter();
                        filter.type = "bandpass";
                        filter.frequency.setValueAtTime(1600, now);
                        filter.Q.value = 2.0;
                        const nGain = this.ctx.createGain();
                        nGain.gain.setValueAtTime(0.18, now);
                        nGain.gain.exponentialRampToValueAtTime(0.001, now + 0.06);
                        noise.connect(filter);
                        filter.connect(nGain);
                        nGain.connect(this.masterGain);
                        noise.start(now);
                        noise.stop(now + 0.06);
                    }
                    break;
                }
                case 1: { // Flying Saucer UFO: Extraterrestrial modulated vibrato explosion
                    const osc = this.ctx.createOscillator();
                    const mod = this.ctx.createOscillator();
                    const modGain = this.ctx.createGain();
                    const gain = this.ctx.createGain();

                    mod.type = "sawtooth";
                    mod.frequency.setValueAtTime(45, now);
                    modGain.gain.setValueAtTime(220, now);
                    modGain.gain.exponentialRampToValueAtTime(10, now + 0.18);
                    mod.connect(modGain);
                    modGain.connect(osc.frequency);

                    osc.type = "triangle";
                    osc.frequency.setValueAtTime(740, now);
                    osc.frequency.exponentialRampToValueAtTime(90, now + 0.18);
                    gain.gain.setValueAtTime(0.25, now);
                    gain.gain.exponentialRampToValueAtTime(0.001, now + 0.18);

                    osc.connect(gain);
                    gain.connect(this.masterGain);
                    mod.start(now);
                    osc.start(now);
                    mod.stop(now + 0.18);
                    osc.stop(now + 0.18);
                    break;
                }
                case 2: { // Orbital Defense Satellite: High-voltage capacitor discharge & laser crackle
                    const osc = this.ctx.createOscillator();
                    const gain = this.ctx.createGain();
                    osc.type = "sawtooth";
                    osc.frequency.setValueAtTime(1450, now);
                    osc.frequency.exponentialRampToValueAtTime(160, now + 0.14);
                    gain.gain.setValueAtTime(0.22, now);
                    gain.gain.exponentialRampToValueAtTime(0.001, now + 0.14);
                    osc.connect(gain);
                    gain.connect(this.masterGain);
                    osc.start(now);
                    osc.stop(now + 0.14);

                    const noise = this.createNoiseBuffer(0.14);
                    if (noise) {
                        const filter = this.ctx.createBiquadFilter();
                        filter.type = "highpass";
                        filter.frequency.setValueAtTime(2200, now);
                        const nGain = this.ctx.createGain();
                        nGain.gain.setValueAtTime(0.19, now);
                        nGain.gain.exponentialRampToValueAtTime(0.001, now + 0.14);
                        noise.connect(filter);
                        filter.connect(nGain);
                        nGain.connect(this.masterGain);
                        noise.start(now);
                        noise.stop(now + 0.14);
                    }
                    break;
                }
                case 3: { // Fast Attack Interceptor: Supersonic Doppler crash & thruster sputter
                    const osc = this.ctx.createOscillator();
                    const gain = this.ctx.createGain();
                    osc.type = "sawtooth";
                    osc.frequency.setValueAtTime(1050, now);
                    osc.frequency.exponentialRampToValueAtTime(75, now + 0.22);
                    gain.gain.setValueAtTime(0.28, now);
                    gain.gain.exponentialRampToValueAtTime(0.001, now + 0.22);
                    osc.connect(gain);
                    gain.connect(this.masterGain);
                    osc.start(now);
                    osc.stop(now + 0.22);

                    const noise = this.createNoiseBuffer(0.22);
                    if (noise) {
                        const filter = this.ctx.createBiquadFilter();
                        filter.type = "lowpass";
                        filter.frequency.setValueAtTime(1200, now);
                        const nGain = this.ctx.createGain();
                        nGain.gain.setValueAtTime(0.22, now);
                        nGain.gain.exponentialRampToValueAtTime(0.001, now + 0.22);
                        noise.connect(filter);
                        filter.connect(nGain);
                        nGain.connect(this.masterGain);
                        noise.start(now);
                        noise.stop(now + 0.22);
                    }
                    break;
                }
                case 4: { // Alien Mothership Dreadnought: Deep-space reactor core meltdown
                    const sub = this.ctx.createOscillator();
                    const subGain = this.ctx.createGain();
                    sub.type = "sawtooth";
                    sub.frequency.setValueAtTime(120, now);
                    sub.frequency.exponentialRampToValueAtTime(32, now + 0.45);
                    subGain.gain.setValueAtTime(0.36, now);
                    subGain.gain.exponentialRampToValueAtTime(0.001, now + 0.45);
                    sub.connect(subGain);
                    subGain.connect(this.masterGain);
                    sub.start(now);
                    sub.stop(now + 0.45);

                    const noise = this.createNoiseBuffer(0.45);
                    if (noise) {
                        const filter = this.ctx.createBiquadFilter();
                        filter.type = "lowpass";
                        filter.frequency.setValueAtTime(650, now);
                        filter.frequency.exponentialRampToValueAtTime(100, now + 0.45);
                        const nGain = this.ctx.createGain();
                        nGain.gain.setValueAtTime(0.32, now);
                        nGain.gain.exponentialRampToValueAtTime(0.001, now + 0.45);
                        noise.connect(filter);
                        filter.connect(nGain);
                        nGain.connect(this.masterGain);
                        noise.start(now);
                        noise.stop(now + 0.45);
                    }
                    break;
                }
            }
        },

        // Duke 1 Classic Theme: Cyber-industrial robotic explosions and servo meltdowns
        playDukeMonsterDie: function (type, now) {
            switch (type) {
                case 0: { // PatrolDroid: Short-circuit capacitor pop & electrical crackle
                    const osc = this.ctx.createOscillator();
                    const gain = this.ctx.createGain();
                    osc.type = "square";
                    osc.frequency.setValueAtTime(760, now);
                    osc.frequency.exponentialRampToValueAtTime(120, now + 0.08);
                    gain.gain.setValueAtTime(0.22, now);
                    gain.gain.exponentialRampToValueAtTime(0.001, now + 0.08);
                    osc.connect(gain);
                    gain.connect(this.masterGain);
                    osc.start(now);
                    osc.stop(now + 0.08);

                    if (this.noiseBuffer) {
                        const noise = this.ctx.createBufferSource();
                        noise.buffer = this.noiseBuffer;
                        const filter = this.ctx.createBiquadFilter();
                        filter.type = "bandpass";
                        filter.frequency.setValueAtTime(1600, now);
                        filter.Q.setValueAtTime(2.5, now);
                        const nGain = this.ctx.createGain();
                        nGain.gain.setValueAtTime(0.26, now);
                        nGain.gain.exponentialRampToValueAtTime(0.001, now + 0.12);
                        noise.connect(filter);
                        filter.connect(nGain);
                        nGain.connect(this.masterGain);
                        noise.start(now);
                        noise.stop(now + 0.12);
                    }
                    break;
                }
                case 1: { // HoverDrone: Gyro-turbine blowout & descending pitch dive
                    const osc = this.ctx.createOscillator();
                    const gain = this.ctx.createGain();
                    osc.type = "sawtooth";
                    osc.frequency.setValueAtTime(1200, now);
                    osc.frequency.exponentialRampToValueAtTime(80, now + 0.18);
                    gain.gain.setValueAtTime(0.24, now);
                    gain.gain.exponentialRampToValueAtTime(0.001, now + 0.18);

                    // 45Hz rotor flutter modulation
                    const am = this.ctx.createOscillator();
                    const amGain = this.ctx.createGain();
                    am.type = "square";
                    am.frequency.setValueAtTime(45, now);
                    amGain.gain.setValueAtTime(0.08, now);
                    am.connect(amGain);
                    amGain.connect(gain.gain);
                    am.start(now);
                    am.stop(now + 0.18);

                    osc.connect(gain);
                    gain.connect(this.masterGain);
                    osc.start(now);
                    osc.stop(now + 0.18);
                    break;
                }
                case 2: { // CeilingTurret: High-voltage capacitor overload zap & metallic chassis clatter
                    const osc = this.ctx.createOscillator();
                    const gain = this.ctx.createGain();
                    osc.type = "triangle";
                    osc.frequency.setValueAtTime(1800, now);
                    osc.frequency.exponentialRampToValueAtTime(260, now + 0.06);
                    gain.gain.setValueAtTime(0.25, now);
                    gain.gain.exponentialRampToValueAtTime(0.001, now + 0.06);
                    osc.connect(gain);
                    gain.connect(this.masterGain);
                    osc.start(now);
                    osc.stop(now + 0.06);

                    // Metallic clang
                    const clang = this.ctx.createOscillator();
                    const cGain = this.ctx.createGain();
                    clang.type = "sawtooth";
                    clang.frequency.setValueAtTime(520, now);
                    clang.frequency.exponentialRampToValueAtTime(110, now + 0.22);
                    cGain.gain.setValueAtTime(0.22, now);
                    cGain.gain.exponentialRampToValueAtTime(0.001, now + 0.22);
                    clang.connect(cGain);
                    cGain.connect(this.masterGain);
                    clang.start(now);
                    clang.stop(now + 0.22);
                    break;
                }
                case 3: { // MechaHound: Dual-detuned servo screech & hydraulic steam release
                    const osc1 = this.ctx.createOscillator();
                    const osc2 = this.ctx.createOscillator();
                    const gain = this.ctx.createGain();
                    osc1.type = "sawtooth";
                    osc2.type = "sawtooth";
                    osc1.frequency.setValueAtTime(820, now);
                    osc2.frequency.setValueAtTime(855, now);
                    osc1.frequency.exponentialRampToValueAtTime(280, now + 0.10);
                    osc2.frequency.exponentialRampToValueAtTime(295, now + 0.10);
                    gain.gain.setValueAtTime(0.20, now);
                    gain.gain.exponentialRampToValueAtTime(0.001, now + 0.10);
                    osc1.connect(gain);
                    osc2.connect(gain);
                    gain.connect(this.masterGain);
                    osc1.start(now);
                    osc2.start(now);
                    osc1.stop(now + 0.10);
                    osc2.stop(now + 0.10);

                    if (this.noiseBuffer) {
                        const hiss = this.ctx.createBufferSource();
                        hiss.buffer = this.noiseBuffer;
                        const filter = this.ctx.createBiquadFilter();
                        filter.type = "highpass";
                        filter.frequency.setValueAtTime(2200, now);
                        const hGain = this.ctx.createGain();
                        hGain.gain.setValueAtTime(0.25, now);
                        hGain.gain.exponentialRampToValueAtTime(0.001, now + 0.24);
                        hiss.connect(filter);
                        filter.connect(hGain);
                        hGain.connect(this.masterGain);
                        hiss.start(now);
                        hiss.stop(now + 0.24);
                    }
                    break;
                }
                case 4: // HeavyGuard: Massive thunderous dual-stage heavy mech explosion
                default: {
                    const sub = this.ctx.createOscillator();
                    const subGain = this.ctx.createGain();
                    sub.type = "sine";
                    sub.frequency.setValueAtTime(190, now);
                    sub.frequency.exponentialRampToValueAtTime(28, now + 0.36);
                    subGain.gain.setValueAtTime(0.38, now);
                    subGain.gain.exponentialRampToValueAtTime(0.001, now + 0.36);
                    sub.connect(subGain);
                    subGain.connect(this.masterGain);
                    sub.start(now);
                    sub.stop(now + 0.36);

                    if (this.noiseBuffer) {
                        const blast = this.ctx.createBufferSource();
                        blast.buffer = this.noiseBuffer;
                        const filter = this.ctx.createBiquadFilter();
                        filter.type = "lowpass";
                        filter.frequency.setValueAtTime(900, now);
                        filter.frequency.exponentialRampToValueAtTime(120, now + 0.48);
                        const bGain = this.ctx.createGain();
                        bGain.gain.setValueAtTime(0.40, now);
                        bGain.gain.exponentialRampToValueAtTime(0.001, now + 0.48);
                        blast.connect(filter);
                        filter.connect(bGain);
                        bGain.connect(this.masterGain);
                        blast.start(now);
                        blast.stop(now + 0.48);
                    }
                    break;
                }
            }
        },

        // Forest & Creatures Theme: Organic woodland beast shrieks, squeals, and rustles
        playForestMonsterDie: function (type, now) {
            switch (type) {
                case 0: { // Spiky Boar: Deep guttural grunt / squeal thump with foliage impact
                    const grunt = this.ctx.createOscillator();
                    const gGain = this.ctx.createGain();
                    grunt.type = "triangle";
                    grunt.frequency.setValueAtTime(210, now);
                    grunt.frequency.exponentialRampToValueAtTime(50, now + 0.18);
                    gGain.gain.setValueAtTime(0.28, now);
                    gGain.gain.exponentialRampToValueAtTime(0.001, now + 0.18);
                    grunt.connect(gGain);
                    gGain.connect(this.masterGain);
                    grunt.start(now);
                    grunt.stop(now + 0.18);

                    if (this.noiseBuffer) {
                        const thud = this.ctx.createBufferSource();
                        thud.buffer = this.noiseBuffer;
                        const filter = this.ctx.createBiquadFilter();
                        filter.type = "lowpass";
                        filter.frequency.setValueAtTime(240, now);
                        const tGain = this.ctx.createGain();
                        tGain.gain.setValueAtTime(0.32, now);
                        tGain.gain.exponentialRampToValueAtTime(0.001, now + 0.15);
                        thud.connect(filter);
                        filter.connect(tGain);
                        tGain.connect(this.masterGain);
                        thud.start(now);
                        thud.stop(now + 0.15);
                    }
                    break;
                }
                case 1: { // Giant Hornet: Chitinous wing flutter snap & piercing insect screech
                    const buzz = this.ctx.createOscillator();
                    const bGain = this.ctx.createGain();
                    buzz.type = "sawtooth";
                    buzz.frequency.setValueAtTime(980, now);
                    buzz.frequency.exponentialRampToValueAtTime(240, now + 0.14);
                    bGain.gain.setValueAtTime(0.24, now);
                    bGain.gain.exponentialRampToValueAtTime(0.001, now + 0.14);

                    const fm = this.ctx.createOscillator();
                    const fmGain = this.ctx.createGain();
                    fm.type = "square";
                    fm.frequency.setValueAtTime(220, now);
                    fmGain.gain.setValueAtTime(200, now);
                    fm.connect(fmGain);
                    fmGain.connect(buzz.frequency);
                    fm.start(now);
                    fm.stop(now + 0.14);

                    buzz.connect(bGain);
                    bGain.connect(this.masterGain);
                    buzz.start(now);
                    buzz.stop(now + 0.14);
                    break;
                }
                case 2: { // Canopy Spider: Venomous web-sac rupture & acidic squelch
                    if (this.noiseBuffer) {
                        const squelch = this.ctx.createBufferSource();
                        squelch.buffer = this.noiseBuffer;
                        const filter = this.ctx.createBiquadFilter();
                        filter.type = "bandpass";
                        filter.frequency.setValueAtTime(1800, now);
                        filter.frequency.exponentialRampToValueAtTime(280, now + 0.20);
                        filter.Q.setValueAtTime(4.0, now);
                        const sGain = this.ctx.createGain();
                        sGain.gain.setValueAtTime(0.28, now);
                        sGain.gain.exponentialRampToValueAtTime(0.001, now + 0.20);
                        squelch.connect(filter);
                        filter.connect(sGain);
                        sGain.connect(this.masterGain);
                        squelch.start(now);
                        squelch.stop(now + 0.20);
                    }

                    const drop = this.ctx.createOscillator();
                    const dGain = this.ctx.createGain();
                    drop.type = "triangle";
                    drop.frequency.setValueAtTime(340, now);
                    drop.frequency.exponentialRampToValueAtTime(90, now + 0.12);
                    dGain.gain.setValueAtTime(0.18, now);
                    dGain.gain.exponentialRampToValueAtTime(0.001, now + 0.12);
                    drop.connect(dGain);
                    dGain.connect(this.masterGain);
                    drop.start(now);
                    drop.stop(now + 0.12);
                    break;
                }
                case 3: { // Timber Wolf: Wild woodland wolf death yelp & fading howl
                    const yelp = this.ctx.createOscillator();
                    const yGain = this.ctx.createGain();
                    yelp.type = "sine";
                    yelp.frequency.setValueAtTime(560, now);
                    yelp.frequency.exponentialRampToValueAtTime(180, now + 0.26);
                    yGain.gain.setValueAtTime(0.26, now);
                    yGain.gain.exponentialRampToValueAtTime(0.001, now + 0.26);

                    // 8Hz wolf vibrato
                    const vib = this.ctx.createOscillator();
                    const vGain = this.ctx.createGain();
                    vib.frequency.setValueAtTime(8, now);
                    vGain.gain.setValueAtTime(15, now);
                    vib.connect(vGain);
                    vGain.connect(yelp.frequency);
                    vib.start(now);
                    vib.stop(now + 0.26);

                    yelp.connect(yGain);
                    yGain.connect(this.masterGain);
                    yelp.start(now);
                    yelp.stop(now + 0.26);
                    break;
                }
                case 4: // Grizzly Bear: Deep primal bear roar / bellow
                default: {
                    const roar = this.ctx.createOscillator();
                    const rGain = this.ctx.createGain();
                    roar.type = "sawtooth";
                    roar.frequency.setValueAtTime(105, now);
                    roar.frequency.exponentialRampToValueAtTime(32, now + 0.42);
                    rGain.gain.setValueAtTime(0.36, now);
                    rGain.gain.exponentialRampToValueAtTime(0.001, now + 0.42);

                    const fm = this.ctx.createOscillator();
                    const fmGain = this.ctx.createGain();
                    fm.type = "triangle";
                    fm.frequency.setValueAtTime(42, now);
                    fmGain.gain.setValueAtTime(60, now);
                    fm.connect(fmGain);
                    fmGain.connect(roar.frequency);
                    fm.start(now);
                    fm.stop(now + 0.42);

                    roar.connect(rGain);
                    rGain.connect(this.masterGain);
                    roar.start(now);
                    roar.stop(now + 0.42);
                    break;
                }
            }
        },

        // Underwater Theme: Hydro-acoustic pops, water chimes, and deep depth-charge blasts
        playUnderwaterMonsterDie: function (type, now) {
            switch (type) {
                case 0: { // Sea Urchin / Crab: Chitinous shell crack & aquatic muffled pop
                    if (this.noiseBuffer) {
                        const pop = this.ctx.createBufferSource();
                        pop.buffer = this.noiseBuffer;
                        const filter = this.ctx.createBiquadFilter();
                        filter.type = "bandpass";
                        filter.frequency.setValueAtTime(480, now);
                        filter.Q.setValueAtTime(3.0, now);
                        const pGain = this.ctx.createGain();
                        pGain.gain.setValueAtTime(0.28, now);
                        pGain.gain.exponentialRampToValueAtTime(0.001, now + 0.08);
                        pop.connect(filter);
                        filter.connect(pGain);
                        pGain.connect(this.masterGain);
                        pop.start(now);
                        pop.stop(now + 0.08);
                    }

                    const ping = this.ctx.createOscillator();
                    const pingGain = this.ctx.createGain();
                    ping.type = "sine";
                    ping.frequency.setValueAtTime(760, now);
                    ping.frequency.exponentialRampToValueAtTime(380, now + 0.10);
                    pingGain.gain.setValueAtTime(0.22, now);
                    pingGain.gain.exponentialRampToValueAtTime(0.001, now + 0.10);
                    ping.connect(pingGain);
                    pingGain.connect(this.masterGain);
                    ping.start(now);
                    ping.stop(now + 0.10);
                    break;
                }
                case 1: { // Bioluminescent Jellyfish: Ethereal aquatic chime dissolve
                    const chime = this.ctx.createOscillator();
                    const cGain = this.ctx.createGain();
                    chime.type = "sine";
                    chime.frequency.setValueAtTime(680, now);
                    chime.frequency.exponentialRampToValueAtTime(340, now + 0.25);
                    cGain.gain.setValueAtTime(0.24, now);
                    cGain.gain.exponentialRampToValueAtTime(0.001, now + 0.25);
                    chime.connect(cGain);
                    cGain.connect(this.masterGain);
                    chime.start(now);
                    chime.stop(now + 0.25);
                    break;
                }
                case 2: { // Sea Anemone / Barnacle: Viscous siphon suction release & liquid water jet squirt
                    if (this.noiseBuffer) {
                        const jet = this.ctx.createBufferSource();
                        jet.buffer = this.noiseBuffer;
                        const filter = this.ctx.createBiquadFilter();
                        filter.type = "lowpass";
                        filter.frequency.setValueAtTime(420, now);
                        filter.frequency.exponentialRampToValueAtTime(80, now + 0.18);
                        filter.Q.setValueAtTime(5.0, now);
                        const jGain = this.ctx.createGain();
                        jGain.gain.setValueAtTime(0.28, now);
                        jGain.gain.exponentialRampToValueAtTime(0.001, now + 0.18);
                        jet.connect(filter);
                        filter.connect(jGain);
                        jGain.connect(this.masterGain);
                        jet.start(now);
                        jet.stop(now + 0.18);
                    }
                    break;
                }
                case 3: { // Electric Eel / Shark: Underwater bio-electric spark cavitation burst
                    const zap = this.ctx.createOscillator();
                    const zGain = this.ctx.createGain();
                    zap.type = "sine";
                    zap.frequency.setValueAtTime(560, now);
                    zap.frequency.exponentialRampToValueAtTime(180, now + 0.22);
                    zGain.gain.setValueAtTime(0.26, now);
                    zGain.gain.exponentialRampToValueAtTime(0.001, now + 0.22);

                    // 60Hz ring modulation
                    const rm = this.ctx.createOscillator();
                    const rmGain = this.ctx.createGain();
                    rm.type = "square";
                    rm.frequency.setValueAtTime(60, now);
                    rmGain.gain.setValueAtTime(0.12, now);
                    rm.connect(rmGain);
                    rmGain.connect(zGain.gain);
                    rm.start(now);
                    rm.stop(now + 0.22);

                    zap.connect(zGain);
                    zGain.connect(this.masterGain);
                    zap.start(now);
                    zap.stop(now + 0.22);
                    break;
                }
                case 4: // Giant Crustacean / Megalodon: Deep ocean depth-charge shockwave & bubbling cauldron
                default: {
                    const boom = this.ctx.createOscillator();
                    const bGain = this.ctx.createGain();
                    boom.type = "sine";
                    boom.frequency.setValueAtTime(88, now);
                    boom.frequency.exponentialRampToValueAtTime(18, now + 0.50);
                    bGain.gain.setValueAtTime(0.40, now);
                    bGain.gain.exponentialRampToValueAtTime(0.001, now + 0.50);
                    boom.connect(bGain);
                    bGain.connect(this.masterGain);
                    boom.start(now);
                    boom.stop(now + 0.50);

                    if (this.noiseBuffer) {
                        const rumble = this.ctx.createBufferSource();
                        rumble.buffer = this.noiseBuffer;
                        const filter = this.ctx.createBiquadFilter();
                        filter.type = "lowpass";
                        filter.frequency.setValueAtTime(200, now);
                        const rGain = this.ctx.createGain();
                        rGain.gain.setValueAtTime(0.32, now);
                        rGain.gain.exponentialRampToValueAtTime(0.001, now + 0.50);
                        rumble.connect(filter);
                        filter.connect(rGain);
                        rGain.connect(this.masterGain);
                        rumble.start(now);
                        rumble.stop(now + 0.50);
                    }
                    break;
                }
            }
        },

        // Pickup Chime: bright two-tone retro arpeggio (587Hz -> 880Hz)
        playPickup: function () {
            if (!this.ctx) return;
            this.resume();
            const now = this.ctx.currentTime;

            if (window.gameInterop && (window.gameInterop.currentTheme.includes("space") || window.gameInterop.currentTheme.includes("invader"))) {
                // High-tech cosmic chime ping
                const osc = this.ctx.createOscillator();
                const gain = this.ctx.createGain();
                osc.type = "sine";
                osc.frequency.setValueAtTime(880.00, now); // A5
                osc.frequency.setValueAtTime(1318.51, now + 0.05); // E6
                gain.gain.setValueAtTime(0.20, now);
                gain.gain.exponentialRampToValueAtTime(0.001, now + 0.16);
                osc.connect(gain);
                gain.connect(this.masterGain);
                osc.start(now);
                osc.stop(now + 0.16);
                return;
            }

            if (window.gameInterop && (window.gameInterop.currentTheme.includes("underwater") || window.gameInterop.currentTheme.includes("ocean"))) {
                // Submerged crystal sea pearl ping
                const osc = this.ctx.createOscillator();
                const gain = this.ctx.createGain();
                osc.type = "sine";
                osc.frequency.setValueAtTime(587.33, now); // D5
                osc.frequency.setValueAtTime(880.00, now + 0.05); // A5
                gain.gain.setValueAtTime(0.22, now);
                gain.gain.exponentialRampToValueAtTime(0.001, now + 0.16);
                osc.connect(gain);
                gain.connect(this.masterGain);
                osc.start(now);
                osc.stop(now + 0.16);
                return;
            }

            const osc = this.ctx.createOscillator();
            const gain = this.ctx.createGain();

            osc.type = "square";
            osc.frequency.setValueAtTime(587.33, now); // D5
            osc.frequency.setValueAtTime(880.00, now + 0.05); // A5

            gain.gain.setValueAtTime(0.20, now);
            gain.gain.exponentialRampToValueAtTime(0.001, now + 0.12);

            osc.connect(gain);
            gain.connect(this.masterGain);

            osc.start(now);
            osc.stop(now + 0.12);
        },

        // Player Damage: harsh low-frequency buzz (120Hz -> 50Hz)
        playPlayerDamage: function () {
            if (!this.ctx) return;
            this.resume();
            const now = this.ctx.currentTime;
            const osc = this.ctx.createOscillator();
            const gain = this.ctx.createGain();

            osc.type = "sawtooth";
            osc.frequency.setValueAtTime(120, now);
            osc.frequency.exponentialRampToValueAtTime(50, now + 0.15);

            gain.gain.setValueAtTime(0.28, now);
            gain.gain.exponentialRampToValueAtTime(0.001, now + 0.15);

            osc.connect(gain);
            gain.connect(this.masterGain);

            osc.start(now);
            osc.stop(now + 0.15);
        },

        // Player Die: classic sad descending 4-note retro melody ("wah-wah-wah-waaaah")
        playPlayerDie: function () {
            if (!this.ctx) return;
            this.resume();
            const now = this.ctx.currentTime;
            const notes = [
                { freq: 392.00, start: 0.00, dur: 0.18, endFreq: 375.00 }, // G4
                { freq: 369.99, start: 0.20, dur: 0.18, endFreq: 355.00 }, // F#4
                { freq: 349.23, start: 0.40, dur: 0.18, endFreq: 335.00 }, // F4
                { freq: 329.63, start: 0.60, dur: 0.55, endFreq: 220.00 }  // E4 -> sad slide down
            ];

            for (let i = 0; i < notes.length; i++) {
                const n = notes[i];
                const osc = this.ctx.createOscillator();
                const gain = this.ctx.createGain();

                osc.type = "sawtooth";
                osc.frequency.setValueAtTime(n.freq, now + n.start);
                osc.frequency.linearRampToValueAtTime(n.endFreq, now + n.start + n.dur);

                gain.gain.setValueAtTime(0.24, now + n.start);
                gain.gain.exponentialRampToValueAtTime(0.001, now + n.start + n.dur);

                osc.connect(gain);
                gain.connect(this.masterGain);

                osc.start(now + n.start);
                osc.stop(now + n.start + n.dur);
            }
        },

        // Boss Appear: dramatic retro warning klaxon + deep monstrous rumble
        playBossAppear: function () {
            if (!this.ctx) return;
            this.resume();
            const now = this.ctx.currentTime;

            // 3 pulsing warning siren tones
            for (let i = 0; i < 3; i++) {
                const start = now + i * 0.22;
                const osc = this.ctx.createOscillator();
                const gain = this.ctx.createGain();
                osc.type = "sawtooth";
                osc.frequency.setValueAtTime(220, start);
                osc.frequency.linearRampToValueAtTime(440, start + 0.10);
                osc.frequency.linearRampToValueAtTime(180, start + 0.20);
                gain.gain.setValueAtTime(0.28, start);
                gain.gain.exponentialRampToValueAtTime(0.001, start + 0.21);
                osc.connect(gain);
                gain.connect(this.masterGain);
                osc.start(start);
                osc.stop(start + 0.21);
            }

            // Deep ominous bass roar underneath
            const sub = this.ctx.createOscillator();
            const subGain = this.ctx.createGain();
            sub.type = "triangle";
            sub.frequency.setValueAtTime(95, now);
            sub.frequency.exponentialRampToValueAtTime(42, now + 0.72);
            subGain.gain.setValueAtTime(0.36, now);
            subGain.gain.exponentialRampToValueAtTime(0.001, now + 0.72);
            sub.connect(subGain);
            subGain.connect(this.masterGain);
            sub.start(now);
            sub.stop(now + 0.72);
        },

        // Boss Defeated: massive explosion rumble + triumphant 5-note stage-clear retro fanfare
        playBossDefeated: function () {
            if (!this.ctx) return;
            this.resume();
            const now = this.ctx.currentTime;

            if (this.noiseBuffer) {
                const noise = this.ctx.createBufferSource();
                noise.buffer = this.noiseBuffer;
                const filter = this.ctx.createBiquadFilter();
                filter.type = "lowpass";
                filter.frequency.setValueAtTime(900, now);
                filter.frequency.exponentialRampToValueAtTime(120, now + 0.55);
                const nGain = this.ctx.createGain();
                nGain.gain.setValueAtTime(0.38, now);
                nGain.gain.exponentialRampToValueAtTime(0.001, now + 0.55);
                noise.connect(filter);
                filter.connect(nGain);
                nGain.connect(this.masterGain);
                noise.start(now);
                noise.stop(now + 0.55);
            }

            const fanfare = [
                { freq: 523.25, start: 0.15, dur: 0.12 }, // C5
                { freq: 659.25, start: 0.28, dur: 0.12 }, // E5
                { freq: 783.99, start: 0.41, dur: 0.12 }, // G5
                { freq: 1046.50, start: 0.54, dur: 0.38 } // C6
            ];
            for (let i = 0; i < fanfare.length; i++) {
                const n = fanfare[i];
                const osc = this.ctx.createOscillator();
                const gain = this.ctx.createGain();
                osc.type = "square";
                osc.frequency.setValueAtTime(n.freq, now + n.start);
                gain.gain.setValueAtTime(0.24, now + n.start);
                gain.gain.exponentialRampToValueAtTime(0.001, now + n.start + n.dur);
                osc.connect(gain);
                gain.connect(this.masterGain);
                osc.start(now + n.start);
                osc.stop(now + n.start + n.dur);
            }
        },

        // Ladder Rung Clank (climbing up / descending industrial ladder)
        playLadderStep: function () {
            if (!this.ctx) return;
            this.resume();
            const now = this.ctx.currentTime;
            const osc = this.ctx.createOscillator();
            const gain = this.ctx.createGain();
            osc.type = "square";
            osc.frequency.setValueAtTime(520, now);
            osc.frequency.exponentialRampToValueAtTime(280, now + 0.032);
            gain.gain.setValueAtTime(0.11, now);
            gain.gain.exponentialRampToValueAtTime(0.001, now + 0.032);
            osc.connect(gain);
            gain.connect(this.masterGain);
            osc.start(now);
            osc.stop(now + 0.032);
        },

        // Crate Shatter: snappy wood/steel crunch when shooting an ACME box
        playCrateBreak: function () {
            if (!this.ctx) return;
            this.resume();
            const now = this.ctx.currentTime;
            if (this.noiseBuffer) {
                const n = this.ctx.createBufferSource();
                n.buffer = this.noiseBuffer;
                const bp = this.ctx.createBiquadFilter();
                bp.type = "bandpass";
                bp.frequency.setValueAtTime(920, now);
                bp.frequency.exponentialRampToValueAtTime(220, now + 0.14);
                const g = this.ctx.createGain();
                g.gain.setValueAtTime(0.32, now);
                g.gain.exponentialRampToValueAtTime(0.001, now + 0.14);
                n.connect(bp);
                bp.connect(g);
                g.connect(this.masterGain);
                n.start(now);
                n.stop(now + 0.14);
            }
            const pop = this.ctx.createOscillator();
            const pg = this.ctx.createGain();
            pop.type = "triangle";
            pop.frequency.setValueAtTime(240, now);
            pop.frequency.exponentialRampToValueAtTime(75, now + 0.09);
            pg.gain.setValueAtTime(0.22, now);
            pg.gain.exponentialRampToValueAtTime(0.001, now + 0.09);
            pop.connect(pg);
            pg.connect(this.masterGain);
            pop.start(now);
            pop.stop(now + 0.09);
        },

        // Security Blast Door Unlock: pneumatic hiss + metallic latch chime
        playDoorUnlock: function () {
            if (!this.ctx) return;
            this.resume();
            const now = this.ctx.currentTime;
            if (this.noiseBuffer) {
                const hiss = this.ctx.createBufferSource();
                hiss.buffer = this.noiseBuffer;
                const hp = this.ctx.createBiquadFilter();
                hp.type = "highpass";
                hp.frequency.setValueAtTime(1600, now);
                const hg = this.ctx.createGain();
                hg.gain.setValueAtTime(0.18, now);
                hg.gain.exponentialRampToValueAtTime(0.001, now + 0.22);
                hiss.connect(hp);
                hp.connect(hg);
                hg.connect(this.masterGain);
                hiss.start(now);
                hiss.stop(now + 0.22);
            }
            const chime = [523.25, 783.99];
            for (let i = 0; i < chime.length; i++) {
                const o = this.ctx.createOscillator();
                const g = this.ctx.createGain();
                o.type = "square";
                o.frequency.setValueAtTime(chime[i], now + i * 0.06);
                g.gain.setValueAtTime(0.16, now + i * 0.06);
                g.gain.exponentialRampToValueAtTime(0.001, now + i * 0.06 + 0.12);
                o.connect(g);
                g.connect(this.masterGain);
                o.start(now + i * 0.06);
                o.stop(now + i * 0.06 + 0.12);
            }
        },

        // Nova / EMP Screen-Nuke [Z]: deep bass drop + sparkling plasma sweep
        playNovaBlast: function () {
            if (!this.ctx) return;
            this.resume();
            const now = this.ctx.currentTime;
            const sub = this.ctx.createOscillator();
            const sg = this.ctx.createGain();
            sub.type = "sawtooth";
            sub.frequency.setValueAtTime(180, now);
            sub.frequency.exponentialRampToValueAtTime(38, now + 0.48);
            sg.gain.setValueAtTime(0.34, now);
            sg.gain.exponentialRampToValueAtTime(0.001, now + 0.48);
            sub.connect(sg);
            sg.connect(this.masterGain);
            sub.start(now);
            sub.stop(now + 0.48);

            const sweep = this.ctx.createOscillator();
            const swg = this.ctx.createGain();
            sweep.type = "triangle";
            sweep.frequency.setValueAtTime(320, now);
            sweep.frequency.exponentialRampToValueAtTime(1480, now + 0.28);
            swg.gain.setValueAtTime(0.20, now);
            swg.gain.exponentialRampToValueAtTime(0.001, now + 0.30);
            sweep.connect(swg);
            swg.connect(this.masterGain);
            sweep.start(now);
            sweep.stop(now + 0.30);
        },

        dispatchFlags: function (flags) {
            if (!flags || this.isMuted) return;
            if (flags & 1) this.playPlayerShoot();
            if (flags & 2) this.playStep(1.0);
            if (flags & 4) this.playStep(1.4); // 50% accelerated run step
            if (flags & 8) this.playPlayerJump();
            if (flags & 16) this.playMonsterShoot();
            if (flags & 32) {
                let playedSpecific = false;
                if (flags & 512) { this.playMonsterTypeDie(0); playedSpecific = true; }
                else if (flags & 1024) { this.playMonsterTypeDie(1); playedSpecific = true; }
                else if (flags & 2048) { this.playMonsterTypeDie(2); playedSpecific = true; }
                else if (flags & 4096) { this.playMonsterTypeDie(3); playedSpecific = true; }
                else if (flags & 8192) { this.playMonsterTypeDie(4); playedSpecific = true; }
                if (!playedSpecific) {
                    this.playMonsterDie();
                }
            }
            if (flags & 64) this.playPickup();
            if (flags & 128) this.playPlayerDamage();
            if (flags & 256) this.playPlayerDie();
            if (flags & 16384) this.playBossAppear();
            if (flags & 32768) this.playBossDefeated();
            if (flags & 65536) this.playLadderStep();
            if (flags & 131072) this.playCrateBreak();
            if (flags & 262144) this.playDoorUnlock();
            if (flags & 524288) this.playNovaBlast();
        }
    }
};
