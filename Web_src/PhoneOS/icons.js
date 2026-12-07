// The phone's icons: simple line drawings made for this game.
const I = (() => {
  const s = (d, extra = '') => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" ${extra}>${d}</svg>`;
  return {
    messages: s('<path d="M4 6.5A3.5 3.5 0 0 1 7.5 3h9A3.5 3.5 0 0 1 20 6.5v6a3.5 3.5 0 0 1-3.5 3.5H11l-4.5 4v-4h0A2.5 2.5 0 0 1 4 13.5z"/><path d="M8.5 8.5h7M8.5 11.5h4.5"/>'),
    phone: s('<path d="M6.6 3.5h2.2l1.6 4.2-2 1.4a11 11 0 0 0 6.5 6.5l1.4-2 4.2 1.6v2.2a2.6 2.6 0 0 1-2.8 2.6C10.6 19.4 4.6 13.4 4 6.3a2.6 2.6 0 0 1 2.6-2.8z"/>'),
    camera: s('<path d="M4 8.5A2.5 2.5 0 0 1 6.5 6h1.7l1.4-2h4.8l1.4 2h1.7A2.5 2.5 0 0 1 20 8.5v8a2.5 2.5 0 0 1-2.5 2.5h-11A2.5 2.5 0 0 1 4 16.5z"/><circle cx="12" cy="12.4" r="3.6"/>'),
    gallery: s('<rect x="3.5" y="4" width="17" height="16" rx="3.5"/><circle cx="9" cy="9.5" r="1.8"/><path d="m20 15.5-4.6-4.5-8.9 9"/>'),
    voice: s('<rect x="9" y="3" width="6" height="11" rx="3"/><path d="M5.5 11a6.5 6.5 0 0 0 13 0M12 17.5V21M8.5 21h7"/>'),
    browser: s('<circle cx="12" cy="12" r="8.5"/><path d="M3.5 12h17M12 3.5c2.6 2.4 3.8 5.2 3.8 8.5s-1.2 6.1-3.8 8.5c-2.6-2.4-3.8-5.2-3.8-8.5S9.4 5.9 12 3.5z"/>'),
    profile: s('<circle cx="12" cy="8.5" r="4"/><path d="M4.5 20a7.5 7.5 0 0 1 15 0"/>'),
    music: s('<path d="M9 18V6l10-2.5v12"/><circle cx="6.5" cy="18" r="2.5"/><circle cx="16.5" cy="15.5" r="2.5"/>'),
    house: s('<path d="M4 11 12 4l8 7"/><path d="M6 9.5V20h12V9.5"/><path d="M10 20v-5.5h4V20"/>'),
    admin: s('<path d="M12 3 5 6v5.5c0 4.3 2.9 7.7 7 9.5 4.1-1.8 7-5.2 7-9.5V6z"/><path d="m9 12 2.2 2.2L15.5 10"/>'),
    settings: s('<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.7 1.7 0 0 0-1.8-.3 1.7 1.7 0 0 0-1 1.5V21a2 2 0 0 1-4 0v-.1a1.7 1.7 0 0 0-1.1-1.5 1.7 1.7 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1a1.7 1.7 0 0 0 .3-1.8 1.7 1.7 0 0 0-1.5-1H3a2 2 0 0 1 0-4h.1a1.7 1.7 0 0 0 1.5-1.1 1.7 1.7 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1a1.7 1.7 0 0 0 1.8.3H9a1.7 1.7 0 0 0 1-1.5V3a2 2 0 0 1 4 0v.1a1.7 1.7 0 0 0 1 1.5 1.7 1.7 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1a1.7 1.7 0 0 0-.3 1.8V9a1.7 1.7 0 0 0 1.5 1H21a2 2 0 0 1 0 4h-.1a1.7 1.7 0 0 0-1.5 1z"/>'),
    back: s('<path d="M15 5l-7 7 7 7"/>'),
    fwd: s('<path d="M9 5l7 7-7 7"/>'),
    plus: s('<path d="M12 5v14M5 12h14"/>'),
    compose: s('<path d="M4 20h4L19 9a2.8 2.8 0 0 0-4-4L4 16z"/><path d="m13.5 6.5 4 4"/>'),
    group: s('<circle cx="9" cy="8.5" r="3.3"/><path d="M3 19.5a6 6 0 0 1 12 0"/><circle cx="17" cy="9.5" r="2.6"/><path d="M15.5 14.2A5 5 0 0 1 21 19"/>'),
    send: s('<path d="M4 12 20 4l-5 16-3.5-6.5z"/><path d="m11.5 13.5 8.5-9.5"/>'),
    attach: s('<path d="m20 11.5-8 8a5 5 0 0 1-7-7l8.5-8.5a3.3 3.3 0 0 1 4.7 4.7L9.7 17.2a1.7 1.7 0 0 1-2.4-2.4L15 7.2"/>'),
    mic: s('<rect x="9" y="3" width="6" height="11" rx="3"/><path d="M5.5 11a6.5 6.5 0 0 0 13 0M12 17.5V21"/>'),
    video: s('<rect x="3" y="6.5" width="13" height="11" rx="2.5"/><path d="m16 10.5 5-3v9l-5-3z"/>'),
    hangup: s('<path d="M3 13.5c4.8-4.6 13.2-4.6 18 0l-2.3 2.5-3.2-1.2V12.4c-2.3-.8-4.7-.8-7 0v2.4L5.3 16z"/>', 'fill="currentColor" stroke="none"'),
    mute: s('<path d="M15 9.4V6a3 3 0 0 0-5.7-1.3M9 9v2a3 3 0 0 0 5.1 2.1M18.5 11a6.5 6.5 0 0 1-1.3 3.9M5.5 11a6.5 6.5 0 0 0 10.6 5M12 17.5V21M3 3l18 18"/>'),
    flip: s('<path d="M4 9a8 8 0 0 1 14-3.5L20 7M20 15a8 8 0 0 1-14 3.5L4 17"/><path d="M20 3v4h-4M4 21v-4h4"/>'),
    tv: s('<rect x="3" y="5" width="18" height="12" rx="2.5"/><path d="M8.5 20h7M12 17v3"/>'),
    cast: s('<path d="M3 15.5a5.5 5.5 0 0 1 5.5 5.5M3 11.5a9.5 9.5 0 0 1 9.5 9.5"/><path d="M3 7V6.5A2.5 2.5 0 0 1 5.5 4h13A2.5 2.5 0 0 1 21 6.5v11a2.5 2.5 0 0 1-2.5 2.5H16"/><circle cx="3.6" cy="20.4" r=".6" fill="currentColor"/>'),
    print: s('<rect x="4.5" y="3.5" width="15" height="17" rx="1.5"/><rect x="7.5" y="6.5" width="9" height="8" rx="1"/><path d="m7.5 14.5 3-3 2 2 1.5-1.5 2.5 2.5"/>'),
    trash: s('<path d="M4.5 7h15M10 11v6M14 11v6M6 7l1 12.5A1.6 1.6 0 0 0 8.6 21h6.8a1.6 1.6 0 0 0 1.6-1.5L18 7M9 7V4.5h6V7"/>'),
    heart: s('<path d="M12 20s-7.5-4.6-7.5-10A4.4 4.4 0 0 1 12 7.4 4.4 4.4 0 0 1 19.5 10c0 5.4-7.5 10-7.5 10z"/>'),
    home: s('<path d="M4 11 12 4l8 7M6 9.5V20h12V9.5"/>'),
    reload: s('<path d="M20 11a8 8 0 1 0-2.3 5.7M20 4v7h-7"/>'),
    play: s('<path d="M7 4.5v15l13-7.5z"/>', 'fill="currentColor"'),
    pause: s('<path d="M7 4.5h3.5v15H7zM13.5 4.5H17v15h-3.5z"/>', 'fill="currentColor" stroke="none"'),
    stop: s('<rect x="6" y="6" width="12" height="12" rx="2.5"/>', 'fill="currentColor" stroke="none"'),
    bell: s('<path d="M18 16V11a6 6 0 1 0-12 0v5l-1.5 2h15z"/><path d="M10 20.5a2.2 2.2 0 0 0 4 0"/>'),
    moon: s('<path d="M20 14.5A8.5 8.5 0 1 1 9.5 4a7 7 0 0 0 10.5 10.5z"/>'),
    sun: s('<circle cx="12" cy="12" r="4"/><path d="M12 2.5v2M12 19.5v2M2.5 12h2M19.5 12h2M5.3 5.3l1.4 1.4M17.3 17.3l1.4 1.4M5.3 18.7l1.4-1.4M17.3 6.7l1.4-1.4"/>'),
    door: s('<path d="M6 21V4.5A1.5 1.5 0 0 1 7.5 3h9A1.5 1.5 0 0 1 18 4.5V21M3.5 21h17"/><circle cx="14.5" cy="12.5" r=".9" fill="currentColor"/>'),
    lockic: s('<rect x="5" y="10.5" width="14" height="10" rx="2.5"/><path d="M8 10.5V8a4 4 0 0 1 8 0v2.5"/>'),
    radio: s('<rect x="3" y="8" width="18" height="12" rx="2.5"/><path d="m7 8 9-4.5"/><circle cx="15.5" cy="14" r="2.6"/><path d="M6.5 12.5h4M6.5 15.5h4"/>'),
    star: s('<path d="m12 3.5 2.6 5.5 6 .8-4.4 4.2 1.1 6-5.3-2.9-5.3 2.9 1.1-6L3.4 9.8l6-.8z"/>'),
    send2: s('<path d="M5 12h14M13 6l6 6-6 6"/>'),
    globe: s('<circle cx="12" cy="12" r="8.5"/><path d="M3.5 12h17M12 3.5v17"/>'),
    kick: s('<path d="M15 4.5h3A1.5 1.5 0 0 1 19.5 6v12a1.5 1.5 0 0 1-1.5 1.5h-3M10 16.5 14.5 12 10 7.5M14.5 12h-10"/>'),
    ban: s('<circle cx="12" cy="12" r="8.5"/><path d="m6 6 12 12"/>'),
    wallpaper: s('<rect x="5.5" y="2.5" width="13" height="19" rx="3"/><path d="m5.5 16 4-4 3 3 2-2 4 4"/>'),
  };
})();

// Colours of each app's icon tile.
const APP_COLOURS = {
  messages: 'linear-gradient(145deg,#4fe38c,#14b867)', phone: 'linear-gradient(145deg,#5ee27f,#22b24f)',
  camera: 'linear-gradient(145deg,#636a7a,#2e333d)', gallery: 'linear-gradient(145deg,#ffcf5c,#ff7c6b 55%,#c86bff)',
  voice: 'linear-gradient(145deg,#ff6b81,#e2344f)', browser: 'linear-gradient(145deg,#64b7ff,#2e6bff)',
  profile: 'linear-gradient(145deg,#a98bff,#6d4dff)', music: 'linear-gradient(145deg,#ff7aa8,#ff3d6e)',
  house: 'linear-gradient(145deg,#ffb45c,#ff7f2a)', admin: 'linear-gradient(145deg,#5b6577,#2b3240)',
  settings: 'linear-gradient(145deg,#9aa3b5,#5d6678)',
};

// Built-in wallpapers: soft painted gradients made in CSS.
const WALLPAPERS = {
  aurora: 'radial-gradient(120% 80% at 20% 10%, #3d5afe 0%, transparent 55%), radial-gradient(90% 70% at 90% 30%, #00e5ff66 0%, transparent 60%), radial-gradient(120% 90% at 60% 100%, #b388ff 0%, transparent 60%), #0b0e1f',
  dusk: 'linear-gradient(170deg, #2b1055 0%, #7597de 45%, #ffb199 75%, #ff6f61 100%)',
  mint: 'radial-gradient(100% 70% at 30% 20%, #c8ffe8 0%, transparent 60%), radial-gradient(100% 80% at 90% 90%, #a6e3ff 0%, transparent 60%), #e8fff6',
  peach: 'radial-gradient(110% 70% at 20% 20%, #ffd6e8 0%, transparent 60%), radial-gradient(90% 70% at 90% 80%, #ffe3c2 0%, transparent 60%), #fff2f6',
  nebula: 'radial-gradient(70% 50% at 70% 25%, #ff4fd8aa 0%, transparent 70%), radial-gradient(80% 60% at 20% 70%, #4f6bffaa 0%, transparent 70%), radial-gradient(40% 30% at 50% 50%, #ffffff22 0%, transparent 70%), #07051a',
  forest: 'linear-gradient(180deg, #0f2027 0%, #203a43 50%, #2c5364 100%)',
  sakura: 'radial-gradient(90% 60% at 80% 10%, #ffc1dc 0%, transparent 60%), radial-gradient(80% 60% at 10% 90%, #ffe0ef 0%, transparent 60%), #fff6fa',
  ink: 'linear-gradient(160deg, #141414 0%, #2a2a2a 100%)',
};
