namespace Marketplace;

public static class Assets
{
    public const string Script = """
        document.addEventListener('submit', (event) => {
          const message = event.target.dataset.confirm;
          if (message && !window.confirm(message)) event.preventDefault();
        });
        const workspacePaths = ['/admin', '/customer', '/partner', '/rider'];
        const page = location.pathname.replace(/\/$/, '') || '/';
        for (const link of document.querySelectorAll('nav a')) {
          const path = link.pathname;
          if ((path === '/home' && workspacePaths.includes(page)) ||
              (path !== '/' && (page === path || (path !== '/shop' && page.startsWith(path + '/')))) ||
              (path === '/shop' && page.startsWith('/shop/business/'))) {
            link.setAttribute('aria-current', 'page');
          }
        }
        """;

    public const string Style = """
        :root {
          color-scheme: light;
          font: 16px/1.55 'Avenir Next', Avenir, 'Segoe UI', system-ui, sans-serif;
          color: #291b2b;
          background: #fff8ef;
          --ink: #291b2b;
          --plum: #301b36;
          --muted: #645363;
          --line: #e5d7d5;
          --paper: #fffdf8;
          --yellow: #ffce55;
          --rose: #ff9e8c;
          --accent: #eadcf6;
          --radius: 22px;
        }
        * { box-sizing: border-box; }
        body { margin: 0; }
        a { color: inherit; }
        img { display: block; max-width: 100%; }
        [data-role='Customer'] { --accent: #fce5aa; }
        [data-role='Partner'] { --accent: #e4dbf4; }
        [data-role='Rider'] { --accent: #d8ecd9; }
        [data-role='Admin'] { --accent: #f8dfd9; }
        .header-inner, main, footer { width: min(1248px, calc(100% - 36px)); margin-inline: auto; }
        .site-header { border-bottom: 1px solid var(--line); }
        .header-inner { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 10px 20px; padding-block: 12px; }
        .brand { display: inline-flex; align-items: center; gap: 10px; font-size: 1.7rem; line-height: 1; font-weight: 850; letter-spacing: -.07em; text-decoration: none; }
        .brand-mark { display: inline-grid; place-items: center; width: 39px; height: 39px; border-radius: 12px; background: var(--yellow); font-size: 1.45rem; line-height: 1; letter-spacing: 0; }
        nav, .actions { display: flex; align-items: center; flex-wrap: wrap; gap: 8px 12px; }
        nav { gap: 4px; }
        nav a, nav button { display: inline-flex; align-items: center; justify-content: center; min-height: 44px; padding-inline: 12px; border-radius: 10px; font-size: .88rem; font-weight: 750; text-decoration: none; }
        nav a:hover, nav a[aria-current='page'] { background: var(--accent); }
        nav form, .actions form { margin: 0; }
        main { min-height: calc(100vh - 150px); padding-block: 22px 54px; }
        footer { display: flex; justify-content: space-between; flex-wrap: wrap; gap: 8px; padding-block: 17px 28px; border-top: 1px solid var(--line); color: var(--muted); font-size: .88rem; }
        footer strong { color: var(--ink); }
        h1, h2, h3 { line-height: 1.09; letter-spacing: -.045em; overflow-wrap: anywhere; }
        h1 { margin: 0; font-size: clamp(2.2rem, 5.4vw, 4.3rem); font-weight: 850; }
        h2 { margin: 0 0 14px; font-size: clamp(1.3rem, 2.8vw, 1.8rem); font-weight: 800; }
        h3 { margin: 0 0 8px; font-size: 1.26rem; font-weight: 800; }
        p { overflow-wrap: anywhere; }
        .eyebrow { margin: 0 0 13px; font-size: .75rem; font-weight: 800; letter-spacing: .11em; text-transform: uppercase; }
        .hero { display: grid; color: var(--paper); background: var(--plum); border-radius: 30px; overflow: hidden; }
        .hero-copy { padding: clamp(25px, 5vw, 68px); align-self: center; }
        .hero .eyebrow { color: var(--yellow); }
        .hero h1 { font-size: clamp(2.6rem, 7.3vw, 6.65rem); line-height: .94; letter-spacing: -.075em; }
        .hero em { color: var(--rose); font-family: Georgia, serif; font-weight: 400; letter-spacing: -.075em; }
        .hero-description { margin: 20px 0 24px; max-width: 33ch; color: #f3e6f3; font-size: clamp(1rem, 1.6vw, 1.18rem); }
        .hero .button { background: var(--yellow); color: var(--ink); border-color: var(--yellow); gap: 18px; }
        .hero-media { position: relative; overflow: hidden; background: #a14d36; min-height: 215px; }
        .hero-media img { width: 100%; height: 100%; object-fit: cover; object-position: 54% 52%; position: absolute; }
        .role-section { margin-block-start: clamp(32px, 5.5vw, 62px); scroll-margin-top: 20px; }
        .role-section > h2 { font-size: clamp(1.75rem, 3.6vw, 3rem); margin-block-end: 22px; }
        .role-grid, .metric-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 230px), 1fr)); gap: 16px; }
        .role-card, .panel, .metric { border: 1px solid var(--line); border-radius: var(--radius); background: var(--paper); padding: clamp(16px, 2.3vw, 26px); min-width: 0; }
        .role-card { display: flex; flex-direction: column; align-items: flex-start; }
        .role-card.customer { background: #ffeec1; border-color: #efdb9c; }
        .role-card.partner { background: #eee4fa; border-color: #e0d1ee; }
        .role-card.rider { background: #e4f1e1; border-color: #ccdcca; }
        .role-card.admin { background: #fde5df; border-color: #eed3ca; }
        .role-card h3 { margin-top: 18px; font-size: 1.48rem; }
        .role-card p { margin: 0 0 17px; color: #514052; font-size: .94rem; }
        .role-card .actions { margin-top: auto; }
        .role-icon { width: 44px; height: 44px; display: grid; place-items: center; border-radius: 14px; background: var(--paper); }
        .role-icon i { position: relative; display: block; width: 18px; height: 16px; border: 1.8px solid currentColor; border-radius: 4px; }
        .role-icon i::before, .role-icon i::after { content: ''; position: absolute; }
        .customer .role-icon i { margin-top: 6px; }
        .customer .role-icon i::before { inset: -7px 3px auto; height: 7px; border: 1.8px solid currentColor; border-bottom: 0; border-radius: 6px 6px 0 0; }
        .partner .role-icon i::before { inset: 2px -3px auto; border-top: 2px solid currentColor; }
        .partner .role-icon i::after { inset: auto 2px 0 auto; width: 4px; height: 6px; border: 1.5px solid currentColor; border-bottom: 0; }
        .rider .role-icon i { width: 19px; height: 2px; border: 0; background: currentColor; transform: rotate(-24deg); }
        .rider .role-icon i::after { width: 8px; height: 8px; right: 0; top: -3px; border-top: 2px solid; border-right: 2px solid; transform: rotate(45deg); }
        .admin .role-icon i::before { left: 3px; bottom: 3px; width: 2px; height: 4px; background: currentColor; box-shadow: 4px 0 currentColor, 8px -3px currentColor; }
        .page-heading { background: var(--accent); padding: clamp(20px, 4vw, 42px); border-radius: var(--radius); margin: 0 0 22px; }
        .page-heading > p:last-child { margin-bottom: 0; color: #554459; }
        .panel { margin-block: 14px; }
        .role-grid > .panel { margin-block: 0; }
        .panel > form + form { margin-top: 12px; }
        .panel:has(> label), .panel form:has(label), .auth form { display: grid; align-content: start; gap: 13px; }
        .auth { max-width: 670px; margin: 12px auto 0; border-top: 6px solid var(--rose); }
        .auth .page-heading { background: transparent; padding: 0; }
        .auth .actions { margin-top: 20px; }
        .auth h1 { font-size: clamp(2rem, 5vw, 3.15rem); }
        .auth form > button { justify-self: start; min-width: 124px; }
        label { display: grid; gap: 6px; min-width: 0; font-size: .91rem; font-weight: 720; }
        input, select, button { font: inherit; }
        input:not([type=hidden]), select { width: 100%; min-width: 0; min-height: 46px; padding: 9px 12px; border: 1px solid #9a8798; border-radius: 9px; background: #fff; color: var(--ink); }
        button, .button, .text-link { display: inline-flex; align-items: center; justify-content: center; min-height: 44px; padding: 8px 15px; border: 1px solid transparent; border-radius: 9px; background: var(--plum); color: white; font-weight: 750; text-decoration: none; cursor: pointer; }
        button:hover, .button:hover { filter: brightness(1.12); }
        .button.secondary { background: #f0e6f4; color: var(--plum); border-color: #dccde2; }
        .text-link { color: var(--plum); background: transparent; padding-inline: 5px; text-decoration: underline; text-underline-offset: 4px; }
        :focus-visible { outline: 3px solid #742665; outline-offset: 3px; }
        .hero :focus-visible { outline-color: var(--yellow); }
        .notice { border-radius: 12px; padding: 12px 16px; border: 1px solid; }
        .notice.error { background: #fff0e9; color: #762c16; border-color: #e9bcae; }
        .notice.success { background: #e5f5e7; color: #1c5434; border-color: #bcdcc4; }
        .metric-grid { margin-block-end: 20px; }
        .metric { border-inline-start: 6px solid var(--accent); }
        .metric span, .metric strong { display: block; }
        .metric span, .muted { color: var(--muted); }
        .metric strong { margin-top: 6px; font-size: 1.65rem; overflow-wrap: anywhere; }
        .status { display: inline-flex; margin-block: 4px 8px; padding: 4px 10px; border-radius: 20px; background: var(--accent); color: var(--ink); font-size: .88rem; font-weight: 770; }
        .record { display: flex; justify-content: space-between; flex-wrap: wrap; gap: 14px; align-items: center; padding-block: 12px; border-top: 1px solid var(--line); }
        .record p { margin: 0; color: var(--muted); }
        .table-scroll { overflow: auto; border: 1px solid var(--line); border-radius: 12px; }
        table { width: 100%; border-collapse: collapse; text-align: left; font-variant-numeric: tabular-nums; }
        th, td { padding: 9px 12px; border-bottom: 1px solid var(--line); white-space: nowrap; }
        th { background: var(--accent); font-size: .87rem; }
        tbody tr:nth-child(even) { background: #fbf5f4; }
        tbody tr:last-child td { border-bottom: 0; }
        .skip { position: fixed; top: -80px; left: 12px; padding: 10px; background: white; }
        .skip:focus { top: 10px; z-index: 1; }
        .tracker { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 6px; margin: 10px 0 14px; padding: 0; list-style: none; counter-reset: step; }
        .tracker li { position: relative; padding-top: 30px; font-size: .82rem; font-weight: 720; color: var(--muted); text-align: center; }
        .tracker li::before { counter-increment: step; content: counter(step); position: absolute; top: 0; left: 50%; transform: translateX(-50%); width: 24px; height: 24px; display: grid; place-items: center; border-radius: 50%; background: #efe6e4; color: var(--muted); font-size: .78rem; z-index: 1; }
        .tracker li::after { content: ''; position: absolute; top: 11px; left: -50%; width: 100%; height: 3px; background: #efe6e4; }
        .tracker li:first-child::after { display: none; }
        .tracker li.done, .tracker li.now { color: var(--ink); }
        .tracker li.done::before { content: '✓'; background: #2f7a4b; color: white; }
        .tracker li.done::after, .tracker li.now::after { background: #2f7a4b; }
        .tracker li.now::before { background: var(--yellow); color: var(--ink); box-shadow: 0 0 0 4px #ffce5555; }
        .tracker small { display: block; font-weight: 500; color: var(--muted); }
        .tracker.cancelled li { text-decoration: line-through; opacity: .55; }
        .eta { margin: 0 0 12px; padding: 10px 14px; border-radius: 12px; background: #fff4d6; border: 1px solid #f1dc9c; }
        .eta small { display: block; color: var(--muted); }
        .eta.late { background: #fff0e9; border-color: #e9bcae; }
        .jump { display: flex; flex-wrap: wrap; gap: 8px; margin: 0 0 18px; }
        .jump a { padding: 6px 12px; border-radius: 20px; background: var(--paper); border: 1px solid var(--line); text-decoration: none; font-weight: 700; font-size: .9rem; }
        .jump a:hover { background: var(--accent); }
        section[id] { scroll-margin-top: 16px; }
        @media (min-width: 580px) {
          .auth form:has(input[name='first_name']) { grid-template-columns: repeat(2, minmax(0, 1fr)); }
          .auth form:has(input[name='first_name']) > button { grid-column: 1 / -1; }
          .landing-roles { grid-template-columns: repeat(2, minmax(0, 1fr)); }
        }
        @media (min-width: 820px) {
          main { padding-block-start: 32px; }
          .hero { grid-template-columns: 1.06fr 1fr; min-height: 505px; }
          .landing-roles { grid-template-columns: repeat(4, minmax(0, 1fr)); }
        }
        @media (max-width: 579px) {
          .hero { border-radius: 23px; }
          .hero-media { min-height: 0; aspect-ratio: 1.64; }
          .hero-media img { object-position: 50% 43%; }
          .header-inner, main, footer { width: calc(100% - 30px); }
        }
        """;
}
