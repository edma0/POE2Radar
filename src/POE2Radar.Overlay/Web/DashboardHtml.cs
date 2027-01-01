namespace POE2Radar.Overlay.Web;

/// <summary>
/// Self-contained web dashboard served at <c>GET /</c> by <see cref="ApiServer"/>. One inlined
/// HTML/CSS/JS document — no external assets beyond Google Fonts. The Console tab reads/writes
/// radar/visual settings via <c>/api/settings</c> (the only writes it makes — flags + calibration,
/// never flask/automation); the Filters tab manages watched/hidden lists via <c>/api/watched</c> /
/// <c>/api/hidden</c>; the Dashboard tab polls the same-origin read endpoints (<c>/state</c>,
/// <c>/entities</c>, <c>/landmarks</c>, <c>/api/nav</c>).
/// </summary>
internal static class DashboardHtml
{
    public const string Page = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1" />
<title>POE2Radar — Console</title>
<!-- Self-contained: no external fonts/CDNs. Falls back to local system serif/mono fonts. -->
<style>
  :root{
    --bg:#0a0907; --bg2:#100d09; --panel:#15110b; --panel2:#1b1610;
    --line:#3a2f1d; --line-soft:#271f14;
    --ink:#e8dcc2; --ink-dim:#9c8e72; --ink-faint:#6b5f49;
    --gold:#c8a049; --gold-bright:#ecca7e; --gold-deep:#8a6d34;
    --blood:#9c342a; --blood-bright:#d6584a;
    --rare:#f1e36b; --magic:#7f93ff; --unique:#d2641e; --normal:#cdc6b4;
    --good:#79b06a; --poi:#4bb3c4;
    --shadow:0 18px 40px -20px rgba(0,0,0,.9);
  }
  *{box-sizing:border-box}
  html,body{height:100%}
  body{
    margin:0; background:
      radial-gradient(120% 90% at 50% -10%, #1a150d 0%, var(--bg) 55%) fixed,
      var(--bg);
    color:var(--ink);
    font-family:"IBM Plex Mono","Consolas",ui-monospace,monospace;
    font-size:13px; line-height:1.5;
    -webkit-font-smoothing:antialiased;
    overflow:hidden;
  }
  /* grain + vignette atmosphere */
  body::before{
    content:""; position:fixed; inset:0; pointer-events:none; z-index:999;
    background:radial-gradient(120% 120% at 50% 40%, transparent 58%, rgba(0,0,0,.55) 100%);
    mix-blend-mode:multiply;
  }
  body::after{
    content:""; position:fixed; inset:0; pointer-events:none; z-index:998; opacity:.045;
    background-image:url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='160' height='160'%3E%3Cfilter id='n'%3E%3CfeTurbulence type='fractalNoise' baseFrequency='.9' numOctaves='2'/%3E%3C/filter%3E%3Crect width='100%25' height='100%25' filter='url(%23n)'/%3E%3C/svg%3E");
  }

  .shell{display:grid; grid-template-rows:auto 1fr; height:100vh}

  /* ── masthead ── */
  header{
    display:flex; align-items:center; gap:20px; padding:14px 26px;
    border-bottom:1px solid var(--line);
    background:linear-gradient(180deg, rgba(30,24,14,.6), transparent);
  }
  .mark{display:flex; align-items:baseline; gap:12px}
  .mark h1{
    font-family:"Cinzel","Georgia",serif; font-weight:700; font-size:22px; margin:0;
    letter-spacing:.14em; color:var(--gold-bright);
    text-shadow:0 1px 0 #000, 0 0 22px rgba(200,160,73,.25);
  }
  .mark .sub{font-size:10px; letter-spacing:.42em; color:var(--ink-faint); text-transform:uppercase}
  .hgap{flex:1}
  .conn{display:flex; align-items:center; gap:9px; font-size:11px; letter-spacing:.1em; color:var(--ink-dim); text-transform:uppercase}
  .dot{width:9px; height:9px; border-radius:50%; background:var(--blood); box-shadow:0 0 0 0 rgba(214,88,74,.5); }
  .conn.live .dot{background:var(--good); animation:pulse 2.2s infinite}
  @keyframes pulse{0%{box-shadow:0 0 0 0 rgba(121,176,106,.5)}70%{box-shadow:0 0 0 7px rgba(121,176,106,0)}100%{box-shadow:0 0 0 0 rgba(121,176,106,0)}}
  .area-chip{
    font-family:"Cinzel","Georgia",serif; letter-spacing:.08em; color:var(--ink);
    border:1px solid var(--line); padding:5px 14px; border-radius:2px;
    background:var(--panel); font-size:13px;
  }
  .area-chip b{color:var(--gold-bright); font-weight:600}

  /* ── body grid ── */
  .body{display:grid; grid-template-columns:300px 1fr; gap:0; min-height:0}
  aside{
    border-right:1px solid var(--line); padding:22px 22px 0;
    overflow-y:auto; background:linear-gradient(180deg, rgba(20,16,10,.5), transparent 220px);
  }
  main{display:grid; grid-template-rows:auto 1fr; min-height:0; min-width:0}

  /* ── vitals ── */
  .vital{margin-bottom:18px}
  .vital .vlabel{display:flex; justify-content:space-between; font-size:10px; letter-spacing:.18em; text-transform:uppercase; color:var(--ink-dim); margin-bottom:6px}
  .vital .vlabel .num{color:var(--ink); font-weight:600}
  .bar{height:9px; border:1px solid var(--line); background:#0c0a07; border-radius:1px; overflow:hidden; position:relative}
  .bar > i{display:block; height:100%; transition:width .35s ease}
  .bar.hp > i{background:linear-gradient(90deg,#6e1f18,var(--blood-bright))}
  .bar.es > i{background:linear-gradient(90deg,#1f6e63,#33e0c4)}
  .bar.mana > i{background:linear-gradient(90deg,#23306e,var(--magic))}

  .sect{font-family:"Cinzel","Georgia",serif; font-size:12px; letter-spacing:.22em; text-transform:uppercase; color:var(--gold); margin:24px 0 12px; display:flex; align-items:center; gap:10px}
  .sect::after{content:""; flex:1; height:1px; background:linear-gradient(90deg,var(--line),transparent)}

  .kv{display:flex; justify-content:space-between; padding:5px 0; border-bottom:1px dotted var(--line-soft); font-size:12px}
  .kv span:first-child{color:var(--ink-faint); letter-spacing:.04em}
  .kv span:last-child{color:var(--ink); font-weight:500}

  .tally{display:grid; grid-template-columns:1fr 1fr; gap:7px; margin-top:4px}
  .tally .t{border:1px solid var(--line-soft); background:var(--panel); padding:9px 10px; border-radius:2px}
  .tally .t .n{font-size:20px; font-weight:600; color:var(--gold-bright); font-family:"Cinzel","Georgia",serif; line-height:1}
  .tally .t .l{font-size:9px; letter-spacing:.16em; text-transform:uppercase; color:var(--ink-faint); margin-top:4px}

  /* ── zone leveling notes ── */
  .znotes{margin-top:12px; padding:11px 13px; border:1px solid var(--line-soft); border-left:2px solid var(--gold-deep); border-radius:2px; background:var(--panel); white-space:pre-wrap; font-size:11px; line-height:1.5; color:var(--ink-dim); max-height:240px; overflow:auto}
  .znotes .zt{font-family:"Cinzel","Georgia",serif; font-size:11px; letter-spacing:.1em; color:var(--gold-bright); margin-bottom:6px; white-space:normal}

  /* ── tabs ── */
  .tabs{display:flex; gap:2px; padding:14px 26px 0; border-bottom:1px solid var(--line)}
  .tab{
    font-family:"Cinzel","Georgia",serif; font-size:12px; letter-spacing:.16em; text-transform:uppercase;
    color:var(--ink-faint); background:transparent; border:1px solid transparent; border-bottom:none;
    padding:9px 20px; cursor:pointer; border-radius:3px 3px 0 0; position:relative; top:1px;
  }
  .tab:hover{color:var(--ink-dim)}
  .tab.on{color:var(--gold-bright); background:var(--panel); border-color:var(--line); }
  .tab.on::after{content:""; position:absolute; left:0; right:0; bottom:-1px; height:2px; background:var(--panel)}

  .view{overflow:auto; padding:22px 26px; min-height:0}
  .view[hidden]{display:none}
  /* ── atlas tab ── */
  .arow{display:grid; grid-template-columns:minmax(200px,2fr) minmax(120px,1.4fr) 120px; gap:10px; align-items:center;
        padding:5px 10px; border-bottom:1px solid var(--line); font-size:13px}
  .arow.ahead{font-weight:600; color:var(--ink-dim); border-bottom:1px solid var(--line); position:sticky; top:0; background:var(--panel)}
  .arow.val{background:rgba(255,168,38,.07)}
  .arow .acode{font-family:ui-monospace,Consolas,monospace; color:var(--ink)}
  .arow.val .acode{color:var(--gold-bright)}
  .arow .aname{color:var(--ink-dim)}
  .arow .aid{display:inline-block; min-width:22px; color:var(--ink-dim); font-family:ui-monospace,Consolas,monospace}
  .rin{color:#6ee787; font-weight:600} .rno{color:var(--ink-dim); opacity:.5}
  .arow.nrow{grid-template-columns:60px minmax(90px,1fr) minmax(200px,2fr) 130px; cursor:pointer}
  .arow.nrow:hover{background:rgba(255,255,255,.04)}
  .arow.nrow.sel{background:rgba(60,220,255,.16); outline:1px solid var(--edge,#3cdcff)}
  .amono{font-family:ui-monospace,Consolas,monospace; color:var(--ink-dim); font-size:12px}
  .ntag{font-size:10px; font-weight:600; padding:0 6px; border-radius:8px; border:1px solid var(--line); margin-right:3px}
  .ntag.tc{color:#ff9f43;border-color:#a35a00} .ntag.tv{color:var(--ink-dim)} .ntag.tu{color:#6ee787;border-color:#2f6b3f}
  .ntag.tk{color:#73a6ff;border-color:#2a4a80} .ntag.ts{color:#c98bff;border-color:#5a3a80}
  .akind{font-size:11px; font-weight:600; padding:1px 8px; border-radius:10px; border:1px solid var(--line); color:var(--ink-dim)}
  .akind.k-boss{color:#ff7300; border-color:#ff7300} .akind.k-unique{color:#ff9f43; border-color:#a35a00}
  .akind.k-tower{color:#73a6ff; border-color:#2a4a80} .akind.k-merchant{color:#c98bff; border-color:#5a3a80}

  /* ── controls ── */
  .controls{display:flex; flex-wrap:wrap; gap:8px; align-items:center; margin-bottom:16px}
  .chip{
    font-size:11px; letter-spacing:.06em; color:var(--ink-dim);
    border:1px solid var(--line-soft); background:var(--panel); padding:6px 12px; border-radius:14px; cursor:pointer;
    transition:all .15s;
  }
  .chip:hover{border-color:var(--gold-deep); color:var(--ink)}
  .chip.on{background:var(--gold-deep); border-color:var(--gold); color:#1a140a; font-weight:600}
  .chips{display:flex; flex-wrap:wrap; gap:6px; margin:4px 0 12px}
  input[type=search]{
    font-family:inherit; font-size:12px; color:var(--ink); background:#0c0a07;
    border:1px solid var(--line); border-radius:2px; padding:7px 12px; min-width:200px; flex:1;
  }
  input[type=search]:focus{outline:none; border-color:var(--gold-deep)}
  input[type=search]::placeholder{color:var(--ink-faint)}

  /* ── tables ── */
  table{width:100%; border-collapse:collapse; font-size:12px}
  thead th{
    text-align:left; font-weight:500; font-size:10px; letter-spacing:.14em; text-transform:uppercase;
    color:var(--ink-faint); padding:8px 10px; border-bottom:1px solid var(--line); position:sticky; top:-22px;
    background:var(--bg);
  }
  tbody td{padding:7px 10px; border-bottom:1px solid var(--line-soft); white-space:nowrap}
  tbody tr:hover{background:rgba(200,160,73,.05)}
  .meta{color:var(--ink-faint); font-size:11px; max-width:380px; overflow:hidden; text-overflow:ellipsis}
  .rar-Normal{color:var(--normal)} .rar-Magic{color:var(--magic)} .rar-Rare{color:var(--rare)} .rar-Unique{color:var(--unique)}
  .pill{font-size:9px; letter-spacing:.1em; text-transform:uppercase; padding:2px 7px; border-radius:10px; border:1px solid currentColor}
  .friendly{color:var(--good)} .hostile{color:var(--blood-bright)}
  .num-r{text-align:right; color:var(--ink-dim)}
  .hpbar{width:60px; height:6px; border:1px solid var(--line); border-radius:1px; overflow:hidden; display:inline-block; vertical-align:middle}
  .hpbar > i{display:block; height:100%; background:linear-gradient(90deg,#6e1f18,var(--blood-bright))}

  .lm{display:flex; align-items:center; gap:14px; padding:11px 14px; border:1px solid var(--line-soft); border-radius:3px; margin-bottom:8px; background:var(--panel)}
  .lm:hover{border-color:var(--gold-deep)}
  .lm .name{font-family:"Spectral","Georgia",serif; font-size:15px; color:var(--gold-bright); font-style:italic}
  .lm .path{font-size:10px; color:var(--ink-faint); overflow:hidden; text-overflow:ellipsis; white-space:nowrap}
  .lm .dist{margin-left:auto; font-family:"Cinzel","Georgia",serif; color:var(--ink); font-size:14px; flex:none}
  .lm .dist small{color:var(--ink-faint); font-size:9px; letter-spacing:.1em; display:block; text-align:right}

  .empty{color:var(--ink-faint); text-align:center; padding:60px 0; font-style:italic; font-family:"Spectral","Georgia",serif; font-size:15px}
  ::-webkit-scrollbar{width:10px;height:10px}
  ::-webkit-scrollbar-thumb{background:var(--line); border-radius:5px; border:2px solid var(--bg)}
  ::-webkit-scrollbar-track{background:transparent}

  /* ── console / control panel ── */
  .panel-grid{display:grid; grid-template-columns:repeat(auto-fill,minmax(330px,1fr)); gap:22px; align-items:start}
  .card{border:1px solid var(--line); border-radius:4px; background:var(--panel); padding:18px 22px; box-shadow:var(--shadow)}
  .card h3{font-family:"Cinzel","Georgia",serif; font-size:12px; letter-spacing:.2em; text-transform:uppercase; color:var(--gold); margin:0 0 8px}
  .card h3 .tag{color:var(--ink-faint); font-size:10px; letter-spacing:.1em}
  .row{display:flex; align-items:center; justify-content:space-between; gap:16px; padding:11px 0; border-bottom:1px dotted var(--line-soft)}
  .row:last-child{border-bottom:none}
  .row .rl{font-size:12px; color:var(--ink); min-width:0}
  .row .rl small{display:block; color:var(--ink-faint); font-size:10px; letter-spacing:.03em; margin-top:3px; line-height:1.4}
  .sw{position:relative; width:44px; height:23px; flex:none; cursor:pointer; display:inline-block}
  .sw input{opacity:0; width:0; height:0; position:absolute}
  .sw .track{position:absolute; inset:0; background:#0c0a07; border:1px solid var(--line); border-radius:12px; transition:.2s}
  .sw .knob{position:absolute; top:3px; left:3px; width:15px; height:15px; border-radius:50%; background:var(--ink-faint); transition:.2s}
  .sw input:checked ~ .track{background:var(--gold-deep); border-color:var(--gold)}
  .sw input:checked ~ .knob{transform:translateX(21px); background:var(--gold-bright); box-shadow:0 0 9px -1px var(--gold-bright)}
  .numin{font-family:inherit; font-size:12px; color:var(--ink); background:#0c0a07; border:1px solid var(--line); border-radius:2px; padding:6px 9px; width:96px; text-align:right}
  .numin:focus{outline:none; border-color:var(--gold-deep)}
  .ro{color:var(--gold-bright); font-family:"Cinzel","Georgia",serif; font-size:14px}
  .hint-row{color:var(--ink-faint)!important; font-size:11px!important; font-style:italic}
  .saved{font-size:10px; letter-spacing:.18em; text-transform:uppercase; color:var(--good); opacity:0; transition:opacity .3s}
  .saved.show{opacity:1}

  /* ── icon / mechanic style editors ── */
  .stylerow{display:flex; align-items:center; gap:9px; padding:9px 0; border-bottom:1px dotted var(--line-soft); flex-wrap:wrap}
  .stylerow:last-child{border-bottom:none}
  .stylerow .nm{flex:1 1 110px; min-width:90px; font-size:12px; color:var(--ink)}
  .stylerow .sw{width:38px; height:20px}
  .stylerow .sw .knob{width:13px; height:13px}
  .stylerow .sw input:checked ~ .knob{transform:translateX(18px)}
  input[type=color]{width:30px; height:24px; padding:0; border:1px solid var(--line); background:#0c0a07; border-radius:2px; cursor:pointer; flex:none}
  input[type=range].op{width:78px; accent-color:var(--gold); flex:none}
  .opv{font-size:10px; color:var(--ink-faint); width:30px; text-align:right}
  .numin.sz{width:56px}
  .mechrow{border:1px solid var(--line-soft); border-radius:3px; background:var(--panel2); padding:10px 12px; margin-bottom:8px}
  .mechrow .top{display:flex; align-items:center; gap:9px; margin-bottom:8px}
  .modgroups{display:flex; flex-wrap:wrap; align-items:center; gap:5px; margin:6px 0}
  .modgroup{display:inline-flex; flex-wrap:wrap; align-items:center; gap:4px; border:1px solid var(--line); border-radius:4px; padding:4px; cursor:pointer}
  .modgroup.active{border-color:var(--gold); background:var(--panel)}
  .modterm{display:inline-flex; gap:4px; align-items:center; padding:2px 5px; border-radius:4px; background:rgba(200,160,73,.14)}
  .modterm button{border:0; background:none; color:var(--ink-dim); cursor:pointer; padding:0 2px}
  .modedit{display:flex; gap:5px; align-items:center; margin-bottom:8px}
  .modedit input{flex:1; min-width:0; margin:0}
  .mechrow .top input.mname{flex:1; font-family:inherit; font-size:12px; color:var(--ink); background:#0c0a07; border:1px solid var(--line); border-radius:2px; padding:5px 9px}
  .mechrow .matchin{width:100%; font-family:inherit; font-size:11px; color:var(--ink-dim); background:#0c0a07; border:1px solid var(--line); border-radius:2px; padding:5px 9px; margin-bottom:8px}
  .mechrow .ctl{display:flex; align-items:center; gap:9px; flex-wrap:wrap}
  .mcats{display:flex; align-items:center; gap:6px; flex-wrap:wrap; margin-bottom:8px}
  .mcats-lbl{font-size:10px; letter-spacing:.06em; text-transform:uppercase; color:var(--ink-faint); margin-right:2px}
  .mcats-hint{font-size:10px; font-style:italic; color:var(--ink-faint)}
  .catchip{display:inline-flex; align-items:center; font-size:11px; color:var(--ink-dim); background:#0c0a07; border:1px solid var(--line); border-radius:10px; padding:2px 9px; cursor:pointer; user-select:none}
  .catchip:hover{border-color:var(--gold-deep)}
  .catchip.on{color:var(--bg); background:var(--gold); border-color:var(--gold-bright); font-weight:600}
  .catchip input{display:none}
  /* Display-rule rows: collapsed one-line header, expand to the full editor. */
  .drrow{padding:8px 12px; position:relative}
  .drrow.dragging{opacity:.4; border-color:var(--gold)}
  .drrow.drop-above{box-shadow:inset 0 2px 0 0 var(--gold-bright)}
  .drrow.drop-below{box-shadow:inset 0 -2px 0 0 var(--gold-bright)}
  .drdrag{cursor:grab; color:var(--ink-faint); font-size:13px; line-height:1; padding:2px 3px; user-select:none; flex:none; letter-spacing:-2px}
  .drdrag:hover{color:var(--gold-bright)}
  .drdrag:active{cursor:grabbing}
  .dridx{font-family:monospace; font-size:11px; color:var(--ink-faint); min-width:26px; text-align:right; flex:none; user-select:none}
  .drhead{display:flex; align-items:center; gap:9px; cursor:pointer}
  .drhead .sw{flex:none}
  .drcaret{color:var(--ink-faint); width:10px; font-size:10px; flex:none}
  .drswatch{width:15px; height:15px; flex:none; display:inline-flex}
  .drswatch svg{width:15px; height:15px; display:block}
  .drnm{font-weight:600; color:var(--ink); white-space:nowrap; flex:none; max-width:200px; overflow:hidden; text-overflow:ellipsis}
  .drsum{flex:1 1 auto; min-width:0; color:var(--ink-faint); font-size:11px; white-space:nowrap; overflow:hidden; text-overflow:ellipsis}
  .drbadges{display:inline-flex; gap:4px; flex:none}
  .drbadge{font-size:9px; text-transform:uppercase; letter-spacing:.05em; color:var(--ink-dim); border:1px solid var(--line); border-radius:8px; padding:1px 6px; white-space:nowrap}
  .drbadge.hide{color:var(--blood-bright); border-color:var(--blood)}
  .drrow.off .drnm,.drrow.off .drsum,.drrow.off .drswatch{opacity:.45}
  .drbody{margin-top:10px; padding-top:10px; border-top:1px dotted var(--line-soft)}
  .drbody .top{align-items:center; margin-bottom:8px}
  .drord{display:inline-flex; gap:2px; flex:none}
  .drhead .delbtn{flex:none}
  .ordbtn{font-size:10px; line-height:1; color:var(--ink-dim); background:#0c0a07; border:1px solid var(--line); border-radius:2px; padding:3px 6px; cursor:pointer}
  .ordbtn:hover{color:var(--gold-bright); border-color:var(--gold-deep)}
  .drconds{display:flex; align-items:center; gap:10px; flex-wrap:wrap; margin-bottom:8px}
  .drsel{display:inline-flex; align-items:center; gap:5px; font-size:10px; letter-spacing:.05em; text-transform:uppercase; color:var(--ink-faint)}
  .drsel select{font-family:inherit; font-size:11px; text-transform:none; letter-spacing:0; color:var(--ink); background:#0c0a07; border:1px solid var(--line); border-radius:2px; padding:3px 6px}
  .drsel select:hover{border-color:var(--gold-deep)}
  .drflag{display:inline-flex; align-items:center; gap:5px; font-size:11px; color:var(--ink-dim); cursor:pointer; user-select:none; white-space:nowrap}
  .dr-hideflag{color:var(--blood-bright)}
  .drrow.hideon{opacity:.72}
  .drrow.hideon .iconpick,.drrow.hideon .dr-color,.drrow.hideon .dr-op,.drrow.hideon .dr-size,.drrow.hideon .dr-label,.drrow.hideon .opv{opacity:.4; pointer-events:none}
  /* consolidated HP-bar card: per-rarity grid + shared geometry footer */
  .hpgrid{display:grid; grid-template-columns:30px 64px 1fr 30px 1fr; gap:9px 11px; align-items:center; padding:4px 0 2px}
  .hpgrid input[type=checkbox]{margin:0; justify-self:center}
  .hpgrid .hph{font-size:10px; letter-spacing:.06em; text-transform:uppercase; color:var(--ink-faint); text-align:right}
  .hpgrid .hph:first-child{text-align:left}
  .hpgrid .hpr{font-size:12px; color:var(--ink)}
  .hpgrid .numin{width:100%; min-width:0; padding:5px 8px}
  .hpgrid input[type=color]{width:100%}
  .hpshared{display:flex; gap:16px; flex-wrap:wrap; margin-top:10px; padding-top:11px; border-top:1px dotted var(--line-soft)}
  .hpshared label{display:flex; align-items:center; gap:7px; font-size:11px; color:var(--ink-dim)}
  .hpshared .numin{width:62px}
  .delbtn{font-family:inherit; font-size:11px; color:var(--blood-bright); background:transparent; border:1px solid var(--line); border-radius:2px; padding:4px 9px; cursor:pointer; flex:none}
  .trow-ctl{display:flex; align-items:center; gap:9px; flex:none}

  /* ── SVG icon picker (replaces the plain shape <select>): a button showing the chosen icon's
       silhouette + name, opening a shared popup grid of icon previews. ── */
  .iconpick{display:inline-flex; align-items:center; gap:6px; min-width:104px; background:#0c0a07; border:1px solid var(--line); border-radius:2px; padding:3px 7px; cursor:pointer; flex:none}
  .iconpick:hover{border-color:var(--gold-deep)}
  .iconpick .ipreview{width:15px; height:15px; flex:none; display:inline-flex; color:var(--ink)}
  .iconpick .ipreview svg{width:15px; height:15px; display:block}
  .iconpick .ipname{font-size:11px; color:var(--ink); white-space:nowrap; overflow:hidden; text-overflow:ellipsis}
  .iconpick .ipcar{margin-left:auto; color:var(--ink-faint); font-size:8px}
  #iconPop{position:fixed; z-index:1000; display:none; background:var(--panel2); border:1px solid var(--gold-deep); border-radius:4px; box-shadow:var(--shadow); padding:8px; max-height:300px; overflow:auto}
  #iconPop.open{display:block}
  /* Add-rule picker modal: browse live entities + terrain tiles. */
  #pickPop{position:fixed; inset:0; z-index:1100; display:none; background:rgba(0,0,0,.62); padding:6vh 4vw}
  #pickPop.open{display:flex; justify-content:center; align-items:flex-start}
  .pickbox{display:flex; flex-direction:column; width:min(760px,100%); max-height:88vh; background:var(--panel); border:1px solid var(--gold-deep); border-radius:6px; box-shadow:var(--shadow); overflow:hidden}
  .pickhead{display:flex; align-items:center; gap:10px; padding:12px 14px; border-bottom:1px solid var(--line)}
  .pickhead #pickSearch{flex:1; font-family:inherit; font-size:13px; color:var(--ink); background:#0c0a07; border:1px solid var(--line); border-radius:3px; padding:8px 11px}
  .pickkinds{display:inline-flex; gap:3px}
  .pickclose{font-size:13px; color:var(--ink-dim); background:transparent; border:1px solid var(--line); border-radius:3px; padding:6px 10px; cursor:pointer}
  .pickclose:hover{color:var(--blood-bright); border-color:var(--blood)}
  .picklist{overflow:auto; padding:4px 0}
  .pickrow{display:flex; align-items:center; gap:10px; padding:7px 14px; cursor:pointer; border-bottom:1px dotted var(--line-soft)}
  .pickrow:hover{background:var(--panel2)}
  .pickbadge{flex:none; font-size:9px; text-transform:uppercase; letter-spacing:.05em; color:var(--ink-dim); background:#0c0a07; border:1px solid var(--line); border-radius:8px; padding:2px 7px; min-width:58px; text-align:center}
  .pickbadge.tile{color:var(--poi); border-color:var(--poi)}
  .pickbadge.entity{color:var(--gold)}
  .pickbadge.mod{color:#26d9c0; border-color:#1c9e8c}
  .pickcount{flex:none; font-size:10px; color:var(--ink-dim); font-family:"Cinzel","Georgia",serif}
  .picknm{flex:none; font-weight:600; color:var(--ink); max-width:230px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap}
  .picksub{flex:1; min-width:0; color:var(--ink-faint); font-size:11px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap}
  .pickrar{flex:none; font-size:10px; color:var(--rare)}
  .pickempty{padding:24px 14px; color:var(--ink-faint); font-style:italic; text-align:center}
  .pickfoot{padding:9px 14px; border-top:1px solid var(--line); color:var(--ink-faint); font-size:11px}
  /* Landmarks tab rows */
  .lmrow{display:flex; align-items:center; gap:10px; padding:6px 0; border-bottom:1px dotted var(--line-soft)}
  .lmbadge{flex:none; min-width:48px; text-align:center; font-size:9px; text-transform:uppercase; letter-spacing:.05em; color:var(--ink-dim); border:1px solid var(--line); border-radius:8px; padding:2px 6px}
  .lmbadge.user{color:var(--gold); border-color:var(--gold-deep)}
  .lmbadge.hidden{color:var(--blood-bright); border-color:var(--blood)}
  .lmarea{flex:none; min-width:64px; font-size:11px; color:var(--ink-dim); font-family:"Consolas",monospace}
  .lmlabel{flex:none; width:200px}
  .lmpath{flex:1; min-width:0; color:var(--ink-faint); font-size:11px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap; font-family:"Consolas",monospace}
  .lmrow.sup .lmlabel,.lmrow.sup .lmpath{opacity:.5}
  .ipop-grid{display:grid; grid-template-columns:repeat(6,38px); gap:4px}
  .ipop-cell{display:flex; flex-direction:column; align-items:center; justify-content:center; gap:3px; width:38px; height:40px; border:1px solid transparent; border-radius:3px; cursor:pointer; color:var(--ink)}
  .ipop-cell:hover{border-color:var(--gold); background:#0c0a07}
  .ipop-cell.sel{border-color:var(--gold-bright); background:#0c0a07}
  .ipop-cell svg{width:20px; height:20px; display:block}
  .ipop-cell .cn{font-size:7px; line-height:1; color:var(--ink-faint); max-width:36px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap}
  .delbtn:hover{border-color:var(--blood-bright)}
  .addbtn{font-family:"Cinzel","Georgia",serif; font-size:11px; letter-spacing:.1em; color:var(--gold-bright); background:transparent; border:1px dashed var(--gold-deep); border-radius:3px; padding:8px 14px; cursor:pointer; width:100%; margin-top:4px}
  .addbtn:hover{background:rgba(200,160,73,.07)}

  /* ── dashboard nav list ── */
  .navrow{display:flex; align-items:center; gap:12px; padding:9px 12px; border:1px solid var(--line-soft); border-radius:3px; margin-bottom:6px; background:var(--panel); cursor:pointer}
  .navrow:hover{border-color:var(--gold-deep)}
  .navrow.sel{border-color:var(--gold); background:rgba(200,160,73,.07)}
  .navbtn{width:18px; height:18px; flex:none; border:1px solid var(--ink-faint); border-radius:50%; display:flex; align-items:center; justify-content:center; font-size:11px; color:#120d06; line-height:1}
  .navrow:not(.sel) .navbtn{color:var(--ink-faint)}
  .navname{flex:1; min-width:0; color:var(--ink); overflow:hidden; text-overflow:ellipsis; white-space:nowrap; font-family:"Spectral","Georgia",serif; font-size:14px}
  .navrow.sel .navname{color:var(--gold-bright)}
  .navtag{font-size:9px; letter-spacing:.12em; text-transform:uppercase; color:var(--ink-faint); border:1px solid var(--line-soft); border-radius:10px; padding:2px 8px; flex:none}
  .navdist{font-family:"Cinzel","Georgia",serif; color:var(--ink-dim); font-size:13px; min-width:48px; text-align:right; flex:none}
/* Automation tab */
.auto-hotbar{display:flex;flex-wrap:wrap;gap:8px;margin-top:8px}
.auto-slot{display:flex;align-items:center;gap:8px;padding:7px 10px;border:1px solid var(--border);border-radius:8px;background:rgba(255,255,255,.025);font-size:12px}
.auto-key{display:inline-block;min-width:28px;text-align:center;padding:2px 6px;border-radius:5px;border:1px solid rgba(255,210,77,.45);background:rgba(255,210,77,.10);color:#ffd24d;font-weight:700;font-family:monospace;font-size:11px}
.auto-badge{display:inline-block;padding:2px 8px;border-radius:999px;font-size:11px;font-weight:600;border:1px solid var(--border)}
.auto-badge.ok{color:#66e066;border-color:rgba(102,224,102,.4);background:rgba(102,224,102,.10)}
.auto-badge.warn{color:#ffd24d;border-color:rgba(255,210,77,.45);background:rgba(255,210,77,.10)}
.auto-badge.kill{color:#ff6666;border-color:rgba(255,102,102,.5);background:rgba(255,102,102,.14)}
.auto-badge.off{color:var(--muted);background:rgba(255,255,255,.04)}
.auto-rule{border:1px solid var(--border);border-radius:10px;padding:12px;margin-top:10px;background:rgba(255,255,255,.02)}
.auto-rule.paused{border-color:rgba(255,210,77,.35)}
.auto-rule-hdr{display:flex;flex-wrap:wrap;align-items:center;gap:8px;margin-bottom:8px}
.auto-rule-sub{display:flex;flex-wrap:wrap;align-items:center;gap:10px;font-size:12px;color:var(--muted);margin-bottom:8px}
.auto-conds{display:flex;flex-direction:column;gap:6px;margin:6px 0 8px}
.auto-cond{display:flex;flex-wrap:wrap;align-items:center;gap:6px;padding:6px 8px;border-radius:6px;background:rgba(0,0,0,.22);border:1px solid rgba(255,255,255,.06);font-size:12px}
.auto-cond select,.auto-cond input,.auto-rule select,.auto-rule input[type="text"],.auto-rule input[type="number"]{background:var(--bg);color:var(--text);border:1px solid var(--border);border-radius:5px;padding:4px 7px;font-size:12px}
.auto-btn{padding:4px 9px;border-radius:5px;border:1px solid var(--border);background:rgba(255,255,255,.04);color:var(--text);cursor:pointer;font-size:11px}
.auto-btn:hover{border-color:var(--accent);color:var(--accent)}
.auto-btn.danger:hover{border-color:#ff6666;color:#ff6666}
.auto-buffs{display:flex;flex-wrap:wrap;gap:6px;margin-top:8px}
.auto-buff{padding:2px 7px;border-radius:5px;border:1px solid var(--border);background:rgba(255,255,255,.03);font-family:monospace;font-size:11px;cursor:pointer}
.auto-buff:hover{border-color:var(--accent)}

/* Voidtools Everything-style instant search bars */
.q-hide{display:none!important}
.qbar{display:flex;align-items:center;gap:8px;margin:0 0 12px;flex-wrap:wrap}
.qbar.inline{margin:8px 0 10px}
.qbar-wrap{position:relative;flex:1;min-width:220px;display:flex;align-items:center}
.qbar input[type="search"]{width:100%;padding:7px 64px 7px 11px;font-size:13px;background:#0c0a07;color:var(--ink);border:1px solid var(--line);border-radius:4px}
.qbar input[type="search"]:focus{outline:none;border-color:var(--gold-deep)}
.qbar-clr{position:absolute;right:8px;background:none;border:none;color:var(--ink-dim);cursor:pointer;font-size:15px;line-height:1;padding:2px 5px}
.qbar-clr:hover{color:var(--gold)}
.qbar-cnt{font-size:11px;font-family:monospace;color:var(--gold);background:rgba(224,179,65,.10);border:1px solid rgba(224,179,65,.3);border-radius:999px;padding:2px 8px;white-space:nowrap}
.qbar-cnt.zero{color:#ff7b7b;background:rgba(255,102,102,.10);border-color:rgba(255,102,102,.35)}
.qbar-helpbtn{width:26px;height:28px;padding:0;text-align:center;font-weight:700}
.qbar-help{width:100%;font-size:11.5px;color:var(--ink-dim);background:rgba(0,0,0,.28);border:1px solid var(--line);border-radius:4px;padding:7px 10px;line-height:1.65}
.qbar-help code{color:var(--gold);background:rgba(255,255,255,.06);padding:1px 4px;border-radius:3px;font-family:monospace}
.q-empty{padding:14px 12px;text-align:center;color:var(--ink-dim);font-size:12.5px;border:1px dashed var(--line);border-radius:6px;margin:6px 0}
</style>
</head>
<body>
<a id="updateBanner" href="#" target="_blank" rel="noopener" hidden
   style="display:none;align-items:center;gap:10px;padding:9px 16px;margin:0;background:#e0b341;color:#1a1400;font-weight:600;text-decoration:none">
  <span>&#x2B06; Update available</span><span id="updateMsg" style="font-weight:400"></span><span style="margin-left:auto;text-decoration:underline">Download &rarr;</span>
</a>
<div class="shell">
  <header>
    <div class="mark">
      <h1>POE2RADAR</h1>
    </div>
    <div class="hgap"></div>
    <div class="area-chip" id="areaChip">— <b>·</b></div>
    <div class="conn" id="conn"><span class="dot"></span><span id="connTxt">offline</span></div>
  </header>

  <div class="body">
    <aside>
      <div class="vital">
        <div class="vlabel"><span>Life</span><span class="num" id="hpNum">—</span></div>
        <div class="bar hp"><i id="hpBar" style="width:0"></i></div>
      </div>
      <div class="vital">
        <div class="vlabel"><span>Energy Shield</span><span class="num" id="esNum">—</span></div>
        <div class="bar es"><i id="esBar" style="width:0"></i></div>
      </div>
      <div class="vital">
        <div class="vlabel"><span>Mana</span><span class="num" id="mpNum">—</span></div>
        <div class="bar mana"><i id="mpBar" style="width:0"></i></div>
      </div>

      <div class="sect">Zone</div>
      <div class="kv"><span>Area</span><span id="kAreaName">—</span></div>
      <div class="kv"><span>Area code</span><span id="kArea">—</span></div>
      <div class="kv"><span>Act / Level</span><span id="kAlvl">—</span></div>
      <div class="kv"><span>Map open</span><span id="kMap">—</span></div>
      <div class="kv"><span>Auto-flask</span><span id="kFlask">—</span></div>
      <div id="zoneNotes" class="znotes" hidden></div>

      <div class="sect">Census</div>
      <div class="tally">
        <div class="t"><div class="n" id="cEnt">0</div><div class="l">Entities</div></div>
        <div class="t"><div class="n" id="cPoi">0</div><div class="l">Points of Int.</div></div>
        <div class="t"><div class="n" id="cMon">0</div><div class="l">Monsters</div></div>
        <div class="t"><div class="n" id="cLm">0</div><div class="l">Landmarks</div></div>
      </div>

      <div id="monoCard" hidden>
        <div class="sect">Monolith Rewards</div>
        <div id="monoList" class="znotes" style="display:block"></div>
      </div>

      <div style="height:24px"></div>
    </aside>

    <main>
      <div class="tabs">
        <button class="tab on" data-tab="filters">Rules</button>
        <button class="tab" data-tab="landmarks">Landmarks</button>
        <button class="tab" data-tab="atlas">Atlas</button>
        <button class="tab" data-tab="expedition">Expedition</button>
        <button class="tab" data-tab="value">Item Value</button>
        <button class="tab" data-tab="automation">Automation</button>
        <button class="tab" data-tab="settings">Settings</button>
      </div>

      <section class="view" data-view="filters">
        <div class="panel-grid">
          <div class="card" style="grid-column:1/-1">
            <h3>Display Rules <span class="tag">&middot; one ordered ruleset &mdash; first match wins</span></h3>
            <div class="row"><div class="rl hint-row">The single source of truth for how every entity draws. Each entity is matched <b>top&ndash;to&ndash;bottom</b>; the <b>first enabled rule that matches</b> decides everything &mdash; its icon &amp; color, whether it&rsquo;s hidden, whether it shows an HP bar, and whether it&rsquo;s auto-pathed. Reorder with &#9650;/&#9660; to change precedence. A rule matches on any mix of <i>type, metadata terms, monster mods (auras/buffs), rarity, reaction, life, chest/POI/encounter state</i>; a blank condition means &ldquo;any&rdquo;. No more conflicting filters &mdash; if two rules could match, the higher one wins.</div></div>
            <div class="qbar inline" data-qbar="drules">
              <div class="qbar-wrap">
                <input type="search" id="drSearch" placeholder="Instant search display rules… (space=AND  |=OR  !=NOT  &quot;phrase&quot;  *  &lt;group&gt;  ww:  regex:)" autocomplete="off">
                <button type="button" class="qbar-clr" data-qclr hidden title="Clear search (Esc)">&times;</button>
              </div>
              <span class="qbar-cnt" data-qcnt hidden></span>
              <button type="button" class="chip qbar-helpbtn" data-qhelpbtn title="Search syntax (voidtools Everything-style)">?</button>
              <div class="qbar-help" data-qhelp hidden>
                <b>Everything-style search:</b>
                <code>a b</code> AND &middot; <code>a | b</code> OR (higher precedence) &middot; <code>!term</code> NOT &middot;
                <code>"exact phrase"</code> &middot; <code>*</code> / <code>?</code> wildcards &middot; <code>&lt;a b&gt;</code> or <code>(a b)</code> group &middot;
                <code>ww:</code> whole word &middot; <code>case:</code> case-sensitive &middot; <code>exact:</code> exact &middot;
                <code>startwith:</code> / <code>endwith:</code> &middot; <code>regex:</code> regex
              </div>
            </div>
            <div id="drList"></div>
            <div id="drEmpty" class="q-empty" hidden>No display rules match this search.</div>
            <div class="controls" style="margin:8px 0 0">
              <button class="addbtn" id="drPick" style="width:auto;margin:0;padding:9px 16px">+ Add from game data…</button>
              <button class="addbtn" id="drAdd" style="width:auto;margin:0;padding:9px 16px">+ Add blank rule</button>
            </div>
          </div>
          <div class="card" style="grid-column:1/-1">
            <h3>Hidden <span class="tag">&middot; cull entirely from radar, list &amp; nav</span></h3>
            <div class="row"><div class="rl hint-row">A stronger cut than a Hide rule: entities whose metadata contains a pattern (or matches a <code>*</code>/<code>?</code> glob) are removed <i>everywhere</i> &mdash; overlay, entity list, and navigation &mdash; before the display rules even run.</div></div>
            <div id="hideList" class="controls" style="margin:8px 0 14px"></div>
            <div class="controls" style="margin:0">
              <input type="search" id="hidePattern" placeholder="pattern or glob to hide (e.g. AbyssCrack, *Daemon*)">
              <button class="addbtn" id="hideAdd" style="width:auto;margin:0;padding:8px 16px">+ Hide</button>
            </div>
          </div>
        </div>
        <div style="margin-top:18px; height:14px"><span class="saved" id="savedMsgF">&#10003; saved to config</span></div>
      </section>

      <section class="view" data-view="landmarks" hidden>
        <div class="panel-grid">
          <div class="card" style="grid-column:1/-1">
            <h3>Landmarks <span class="tag">&middot; curated map labels &mdash; view, fix, share</span></h3>
            <div class="row"><div class="rl hint-row">The built-in &ldquo;known&rdquo; map features (boss arenas, exits, loot, waypoints&hellip;), labelled per area. Rename a wrong label, add your own, or hide a bad entry. <b>Export</b> a corrected list to share or submit for baking into a release; <b>Import</b> to load one. (For how a tile <i>draws</i> — icon/color/hide — use a Tile rule on the Rules tab; this is just the labels.)</div></div>
            <div class="controls" style="margin:6px 0 12px">
              <input type="search" id="lmSearch" placeholder="filter by area / tile / label…">
              <button class="chip on" id="lmAreaOnly">This area only</button>
              <span style="flex:1"></span>
              <button class="addbtn" id="lmImport" style="width:auto;margin:0;padding:8px 14px">Import…</button>
              <button class="addbtn" id="lmExport" style="width:auto;margin:0;padding:8px 14px">Export</button>
            </div>
            <div id="lmList"></div>
            <div class="mechrow">
              <div class="top">
                <input class="mname" id="lmArea" placeholder="area (e.g. P2_3, or *)" style="max-width:150px">
                <input class="mname" id="lmPat" placeholder="tile path / pattern">
                <input class="mname" id="lmLabel" placeholder="label">
                <button class="addbtn" id="lmAdd" style="width:auto;margin:0;padding:8px 16px">+ Add</button>
              </div>
            </div>
          </div>
        </div>
        <div style="margin-top:18px; height:14px"><span class="saved" id="savedMsgL">&#10003; saved to config</span></div>
      </section>

      <section class="view" data-view="atlas" hidden>
        <div class="panel-grid">
          <div class="card" style="grid-column:1/-1">
            <h3 style="display:flex;align-items:center;gap:10px">Atlas
              <span class="tag" id="atlasStatus">&mdash;</span>
              <span style="flex:1"></span>
              <button class="chip" id="atlasRefresh" title="Re-read the open Atlas">&#8635; Refresh</button>
              <button class="chip" id="atlasHelp" title="How it works" style="width:28px;padding:6px 0;text-align:center">?</button>
            </h3>

            <!-- help popover (collapsed by default) -->
            <div id="atlasHelpBox" hidden class="hint-row" style="margin:0 0 10px;padding:9px 11px;border:1px solid var(--line);border-radius:6px;line-height:1.6">
              Open the Atlas in-game, then <b>Refresh</b>. Each row is a map type or rolled content read from memory.
              Per row toggle <b>&#9745; Highlight</b> (ring it in-game), <b style="color:#3ddc97">&#8674; Nav</b> (draw a route to it),
              <b style="color:#e0b341">&#10148; Arrow</b> (edge pointer when off-screen) &mdash; independent. Click any column header to sort.
              Hover a tile in-game + press <b>F10</b> to inspect it.
            </div>

            <!-- quick presets -->
            <div class="controls" id="atlasPresets" style="gap:6px;margin:0 0 8px;flex-wrap:wrap">
              <span class="hint-row" style="opacity:.7;margin-right:2px">Quick&nbsp;set:</span>
              <button class="chip" data-preset="castles">Castles</button>
              <button class="chip" data-preset="outposts">Outposts</button>
              <button class="chip" data-preset="citadels">&#9733; Citadels</button>
              <button class="chip" data-preset="deadly">&#9760; Deadly Boss</button>
              <button class="chip" data-preset="bosses">Bosses</button>
              <button class="chip" data-preset="towers">Towers</button>
              <button class="chip" data-preset="uniques">Uniques</button>
            </div>

            <!-- display options (#3 declutter / #5 content icons) — persisted via /api/settings -->
            <div class="controls" id="atlasOpts" style="gap:14px;margin:0 0 8px;flex-wrap:wrap;font-size:12px">
              <label title="Hide maps you've already completed (declutter)"><input type="checkbox" data-atset="atlasHideCompleted"> Hide completed</label>
              <label title="Hide maps you can run right now"><input type="checkbox" data-atset="atlasHideAccessible"> Hide accessible</label>
              <label title="Draw in-game content art above tracked + fogged maps"><input type="checkbox" data-atset="atlasShowContentIcons"> Content icons</label>
              <label title="Content icon size (px)">Icon size <input type="number" data-atset="atlasContentIconSize" min="12" max="64" step="1" style="width:56px"></label>
              <label title="Spacing of the directional arrows along routes">Arrow spacing <input type="number" data-atset="atlasRouteArrowSpacing" min="1.5" max="18" step="0.5" style="width:56px"></label>
            </div>

            <!-- active rules (removable chips) -->
            <div id="atlasActive" style="margin:0 0 8px"></div>

            <!-- group filter + search -->
            <div class="controls" style="gap:6px;margin:0 0 8px;flex-wrap:wrap">
              <button class="chip on" data-group="all">All</button>
              <button class="chip" data-group="Kind">Kind</button>
              <button class="chip" data-group="Type">Type</button>
              <button class="chip" data-group="Content">Content</button>
              <button class="chip" data-group="Map">Map</button>
              <span style="flex:1"></span>
              <button class="chip" id="atlasHlSelOnly">Active only</button>
              <button class="chip" id="atlasHlClear">Clear all</button>
              <input type="search" id="atlasHlFilter" placeholder="search&hellip;" style="width:160px">
            </div>

            <div id="atlasHlTable" style="max-height:460px;overflow:auto;border:1px solid var(--line);border-radius:6px">
              <span class="hint-row" style="padding:8px;display:block">Open the Atlas in-game + Refresh to list filters.</span>
            </div>
          </div>

          <!-- #7 colour groups: a named set of map names that all draw in one ring/label colour. -->
          <div class="card" style="grid-column:1/-1">
            <h3 style="display:flex;align-items:center;gap:10px">Map colour groups
              <span class="hint-row" style="opacity:.7;font-weight:400">recolour a whole category at once (Citadels, Halls, Uniques&hellip;)</span>
              <span style="flex:1"></span>
              <button class="chip" id="atlasGroupAdd">+ Add group</button>
            </h3>
            <div id="atlasGroups"></div>
          </div>
        </div>
      </section>

      <section class="view" data-view="expedition" hidden>
        <div class="qbar" data-qbar="expedition">
          <div class="qbar-wrap">
            <input type="search" id="expSearch" placeholder="Instant search Expedition… (space=AND  |=OR  !=NOT  &quot;phrase&quot;  *  &lt;group&gt;  ww:  regex:)" autocomplete="off">
            <button type="button" class="qbar-clr" data-qclr hidden title="Clear search (Esc)">&times;</button>
          </div>
          <span class="qbar-cnt" data-qcnt hidden></span>
          <button type="button" class="chip qbar-helpbtn" data-qhelpbtn title="Search syntax (voidtools Everything-style)">?</button>
          <div class="qbar-help" data-qhelp hidden>
            <b>Everything-style search:</b>
            <code>a b</code> AND &middot; <code>a | b</code> OR (higher precedence) &middot; <code>!term</code> NOT &middot;
            <code>"exact phrase"</code> &middot; <code>*</code> / <code>?</code> wildcards &middot; <code>&lt;a b&gt;</code> or <code>(a b)</code> group &middot;
            <code>ww:</code> whole word &middot; <code>case:</code> case-sensitive &middot; <code>exact:</code> exact &middot;
            <code>startwith:</code> / <code>endwith:</code> &middot; <code>regex:</code> regex
          </div>
        </div>
        <div id="expEmpty" class="q-empty" hidden>No Expedition settings or modifiers match this search.</div>
        <div class="panel-grid">
          <div class="card" style="grid-column:1/-1">
            <h3 style="display:flex;align-items:center;gap:10px;flex-wrap:wrap">Expedition Explosive Planner
              <span class="tag" id="expStatus">no encounter</span>
              <span style="flex:1"></span>
              <button class="addbtn" id="expStart" style="width:auto;margin:0;padding:7px 14px">&#9654; Start Search</button>
              <button class="chip" id="expStop" style="padding:7px 12px" hidden>&#9632; Stop</button>
              <button class="chip" id="expClear" style="padding:7px 12px">&#10005; Clear</button>
            </h3>
            <div class="row"><div class="rl hint-row">All Expedition settings and scoring live here in the web app. The in-game overlay strictly renders <b>explosive blast circles, pathing lines (#1&ndash;#N), and red X markers on avoided remnants</b>.</div></div>
            <div id="expSummary" class="controls" style="margin:6px 0 10px;gap:10px;flex-wrap:wrap"></div>
            <div id="expStepsWrap" hidden>
              <div style="font-size:12px;opacity:.75;margin:6px 0 4px" id="expScoreHdr"></div>
              <div style="overflow-x:auto"><table id="expStepsTbl" style="width:100%;border-collapse:collapse;font-size:12px;font-family:monospace"></table></div>
            </div>
            <div id="expRemnantsWrap" hidden style="margin-top:10px">
              <div style="font-size:12px;opacity:.75;margin-bottom:4px">Detected Remnants in Area</div>
              <div id="expRemnantsList" style="display:grid;grid-template-columns:repeat(auto-fill,minmax(290px,1fr));gap:6px;font-size:11px"></div>
            </div>
          </div>

          <div class="card" style="grid-column:1/-1">
            <h3>Bricking / Danger Remnants <span class="tag">&middot; avoided by planner &amp; marked with a red X</span></h3>
            <div class="row"><div class="rl hint-row">Toggle mods that brick or threaten your build. Highlighted with a dot when present in your current Expedition.</div></div>
            <div id="expDangerChips" class="controls" style="flex-wrap:wrap;gap:6px;margin-top:6px"></div>
          </div>

          <div class="card">
            <h3>Overlay &amp; Explosives</h3>
            <div class="row"><div class="rl">Enable Expedition overlay</div>
              <label class="sw"><input type="checkbox" data-exp="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Planned explosive circles<small>purple blast rings for suggested placements</small></div>
              <span class="trow-ctl"><input type="color" class="i-color" data-expc="plannedCircleColor"><label class="sw"><input type="checkbox" data-exp="showPlannedCircles"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Placed explosive circles<small>live blast rings for charges you placed</small></div>
              <span class="trow-ctl"><input type="color" class="i-color" data-expc="placedCircleColor"><label class="sw"><input type="checkbox" data-exp="showPlacedCircles"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Merge overlapping circles<small>draw outer perimeter only</small></div>
              <label class="sw"><input type="checkbox" data-exp="mergeOverlappingCircles"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Pathing in 3D world<small>connect Detonator &rarr; #1 &rarr; #N</small></div>
              <span class="trow-ctl"><input type="color" class="i-color" data-expc="worldPathColor"><label class="sw"><input type="checkbox" data-exp="showPathInWorld"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Pathing on large map</div>
              <span class="trow-ctl"><input type="color" class="i-color" data-expc="mapPathColor"><label class="sw"><input type="checkbox" data-exp="showPathOnMap"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Red X on bricking remnants<small>shows why the path curves away</small></div>
              <label class="sw"><input type="checkbox" data-exp="showWarningRemnants"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide A* nav lines in Grand Expeditions<small>keeps monolith reward values visible without path clutter</small></div>
              <label class="sw"><input type="checkbox" data-exp="hideNavPathsInExpedition"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Calculate path hotkey<small>starts the read-only explosive planner during an active Expedition</small></div>
              <select class="numin" style="width:100px" data-exps="calculateHotkey">
                <option value="None">None</option><option value="F1">F1</option><option value="F2">F2</option>
                <option value="F3">F3</option><option value="F4">F4</option><option value="F5">F5</option>
                <option value="Insert">Insert</option><option value="Home">Home</option><option value="End">End</option>
                <option value="PageUp">PageUp</option><option value="PageDown">PageDown</option><option value="Pause">Pause</option>
                <option value="Numpad0">Numpad0</option><option value="Numpad1">Numpad1</option><option value="Numpad2">Numpad2</option>
                <option value="Numpad3">Numpad3</option><option value="Numpad4">Numpad4</option><option value="Numpad5">Numpad5</option>
                <option value="Numpad6">Numpad6</option><option value="Numpad7">Numpad7</option><option value="Numpad8">Numpad8</option><option value="Numpad9">Numpad9</option>
              </select></div>
            <div class="row"><div class="rl">Explosives override<small>0 = auto-read from HUD</small></div>
              <input class="numin" type="number" step="1" min="0" max="40" data-expn="explosivesOverride"></div>
            <div class="row"><div class="rl">Radius override (grid)<small>0 = auto (30 + area %)</small></div>
              <input class="numin" type="number" step="1" min="0" max="200" data-expn="radiusOverrideGrid"></div>
            <div class="row"><div class="rl">Range override (grid)<small>0 = auto (87 + area %)</small></div>
              <input class="numin" type="number" step="1" min="0" max="300" data-expn="rangeOverrideGrid"></div>
            <div class="row"><div class="rl">Search time (seconds)</div>
              <input class="numin" type="number" step="0.5" min="0.5" max="30" data-expn="maxSearchSeconds"></div>
            <div class="row"><div class="rl">Search threads</div>
              <input class="numin" type="number" step="1" min="1" max="4" data-expn="searchThreads"></div>
          </div>

          <div class="card">
            <h3>Target Weights</h3>
            <div class="row"><div class="rl">Monolith value weight (per 1 ex)<small>high-value monoliths (e.g. 222 ex) pull the explosive path</small></div><input class="numin" type="number" step="0.1" min="0" max="10" data-expn="monolithExWeight"></div>
            <div class="row"><div class="rl">Runic Monster (map)</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="runicMonsterWeight"></div>
            <div class="row"><div class="rl">Runic Monster (logbook)</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="runicMonsterLogbookWeight"></div>
            <div class="row"><div class="rl">Normal Monster</div><input class="numin" type="number" step="0.1" min="0" max="10" data-expn="normalMonsterWeight"></div>
            <div class="row"><div class="rl">Currency Chest</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="chestCurrencyWeight"></div>
            <div class="row"><div class="rl">League / Artifact Chest</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="chestLeagueWeight"></div>
            <div class="row"><div class="rl">Waystone / Map Chest</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="chestMapsWeight"></div>
            <div class="row"><div class="rl">Unique Chest</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="chestUniquesWeight"></div>
            <div class="row"><div class="rl">Other Chests</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="chestOtherWeight"></div>
            <div class="row"><div class="rl">Logbook Cave (Runic &times; / Artifact &times;)</div>
              <span class="trow-ctl"><input class="numin" type="number" step="1" min="0" max="20" data-expn="logbookCaveRunicMul" style="width:54px"><input class="numin" type="number" step="1" min="0" max="20" data-expn="logbookCaveArtifactMul" style="width:54px"></span></div>
            <div class="row"><div class="rl">Logbook Boss (Runic &times;)</div><input class="numin" type="number" step="1" min="0" max="30" data-expn="logbookBossRunicMul"></div>
            <div class="controls" style="margin-top:10px">
              <button class="chip" id="expReset">Reset Defaults</button>
              <span class="saved" id="savedMsgExp">&#10003; saved</span>
            </div>
          </div>

          <div class="card" style="grid-column:1/-1">
            <h3>Remnant Upside Modifiers <span class="tag">&middot; Multiplier &times; (1 + Increase) applied to same &amp; later explosives</span></h3>
            <div id="expUpsideTable" style="display:grid;grid-template-columns:repeat(auto-fill,minmax(260px,1fr));gap:8px;margin-top:6px"></div>
          </div>
        </div>
      </section>

      <section class="view" data-view="settings" hidden>
        <div class="qbar" data-qbar="settings">
          <div class="qbar-wrap">
            <input type="search" id="setSearch" placeholder="Instant search Settings… (space=AND  |=OR  !=NOT  &quot;phrase&quot;  *  &lt;group&gt;  ww:  regex:)" autocomplete="off">
            <button type="button" class="qbar-clr" data-qclr hidden title="Clear search (Esc)">&times;</button>
          </div>
          <span class="qbar-cnt" data-qcnt hidden></span>
          <button type="button" class="chip qbar-helpbtn" data-qhelpbtn title="Search syntax (voidtools Everything-style)">?</button>
          <div class="qbar-help" data-qhelp hidden>
            <b>Everything-style search:</b>
            <code>a b</code> AND &middot; <code>a | b</code> OR (higher precedence) &middot; <code>!term</code> NOT &middot;
            <code>"exact phrase"</code> &middot; <code>*</code> / <code>?</code> wildcards &middot; <code>&lt;a b&gt;</code> or <code>(a b)</code> group &middot;
            <code>ww:</code> whole word &middot; <code>case:</code> case-sensitive &middot; <code>exact:</code> exact &middot;
            <code>startwith:</code> / <code>endwith:</code> &middot; <code>regex:</code> regex
          </div>
        </div>
        <div id="setEmpty" class="q-empty" hidden>No settings match this search.</div>
        <div class="panel-grid">
          <div class="card">
            <h3>Radar Display</h3>
            <div class="row"><div class="rl">Show terrain<small>walkable-terrain bitmap</small></div>
              <label class="sw"><input type="checkbox" data-set="showTerrain"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Distant entities<small>Read the sleeping entity map for far monsters, chests and Abyss markers (experimental)</small></div>
              <label class="sw"><input type="checkbox" data-set="showDistantEntities"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Remember Abyss markers<small>retain observed pits, cracks and depths entrances until leaving the area; display rules still apply</small></div>
              <label class="sw"><input type="checkbox" data-set="rememberAbyssMarkers"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Room landmarks<small>Discover campaign objectives from AreaGraph rooms (experimental)</small></div>
              <label class="sw"><input type="checkbox" data-set="showRoomLandmarks"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Community landmarks<small>additional area-scoped tile and live entity targets</small></div>
              <label class="sw"><input type="checkbox" data-set="showCommunityLandmarks"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Auto-select community targets<small>on first area entry when category Auto-Radar is off</small></div>
              <label class="sw"><input type="checkbox" data-set="autoRouteCommunityLandmarks"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Clean objective markers<small>prefer precise live targets, suppress duplicates and retire completed objectives</small></div>
              <label class="sw"><input type="checkbox" data-set="cleanObjectiveMarkers"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Battlefield advisor<small>Suggest troop placement from enemy traits, tags and resistances (experimental)</small></div>
              <label class="sw"><input type="checkbox" data-set="battlefieldAdvisorEnabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Reserve siege slot<small>Reserve B3 for siege in the placement plan</small></div>
              <label class="sw"><input type="checkbox" data-set="battlefieldReserveSiege"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Trial of the Sekhemas<small>Recommended floor route and trial objective markers</small></div>
              <label class="sw"><input type="checkbox" data-set="sekhemasAdvisorEnabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Sekhemas room preference</div><select class="numin selin" data-set="sekhemasProfile">
              <option value="Balanced">Balanced</option><option value="PreserveHonour">Preserve honour</option><option value="Rewards">Rewards</option><option value="NoHit">No-hit</option>
            </select></div>
            <div class="row"><div class="rl">Show player blip<small>blue dot marking your own position</small></div>
              <label class="sw"><input type="checkbox" data-set="showPlayerBlip"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Always show overlay<small>draw even when PoE2 isn&rsquo;t focused (e.g. while tweaking this dashboard); auto-flask stays focus-gated</small></div>
              <label class="sw"><input type="checkbox" data-set="alwaysShowOverlay"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide map on inventory<small>hide the map radar while the inventory is open</small></div>
              <label class="sw"><input type="checkbox" data-set="hideMapOnInventory"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide map on ritual<small>hide the map radar while the ritual favours shop is open</small></div>
              <label class="sw"><input type="checkbox" data-set="hideMapOnRitual"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide map on left panel<small>hide whenever any left-side panel is open (Stash, Character, Social, Vendor, etc.)</small></div>
              <label class="sw"><input type="checkbox" data-set="hideMapOnLeftPanel"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide map on right panel<small>hide whenever any right-side panel is open (Inventory, Skills, etc.)</small></div>
              <label class="sw"><input type="checkbox" data-set="hideMapOnRightPanel"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide map on fullscreen panel<small>hide whenever any fullscreen or large panel is open (Passive Tree, Market, World Map, etc.)</small></div>
              <label class="sw"><input type="checkbox" data-set="hideMapOnFullscreenPanel"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide junk entities<small>suppress cosmetic / FX / daemon dots</small></div>
              <label class="sw"><input type="checkbox" data-set="hideJunk"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Navigation paths<small>draw A&#42; routes to selected landmarks</small></div>
              <label class="sw"><input type="checkbox" data-set="showPath"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Partial navigation routes<small>stop at the closest reachable point if a full path is unavailable</small></div>
              <label class="sw"><input type="checkbox" data-set="allowPartialRoutes"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Curated landmark names<small>community labels (boss / reward / exits)</small></div>
              <label class="sw"><input type="checkbox" data-set="useCuratedLandmarks"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Overlay FPS cap<small>lower = less load on the game; 60 is smooth for a radar (15&ndash;360)</small></div>
              <input class="numin" type="number" step="1" min="15" max="360" data-set="fpsCap"></div>
          </div>
          <div class="card">
            <h3>Campaign Auto-Radar</h3>
            <div class="row"><div class="rl">Automatic routes<small>includes room and community objectives; updates as targets are discovered</small></div><label class="sw"><input type="checkbox" data-ar="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Exits &amp; entrances</div><label class="sw"><input type="checkbox" data-ar="transitions"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Bosses</div><label class="sw"><input type="checkbox" data-ar="bosses"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Waypoints</div><label class="sw"><input type="checkbox" data-ar="waypoints"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Checkpoints</div><label class="sw"><input type="checkbox" data-ar="checkpoints"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Campaign rewards<small>passives, permanent bonuses and quest rewards</small></div><label class="sw"><input type="checkbox" data-ar="rewards"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Mechanics</div><label class="sw"><input type="checkbox" data-ar="mechanics"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Only show routes on full-screen map<small>hide ground route lines when the Tab map is closed</small></div><label class="sw"><input type="checkbox" data-ar="routesOnlyOnFullMap"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl hint-row">Manual route choices remain available. F7 clears routes in the current instance; toggling Auto-Radar again resumes discovery.</div></div>
          </div>
          <div class="card">
            <h3>Monster HP Bars <span class="tag">&middot; by rarity</span></h3>
            <div class="row"><div class="rl hint-row">Toggle the bar on/off per rarity with the <b>On</b> checkbox &mdash; uncheck all to disable HP bars entirely, or leave only the rarities you want. The rest sets the bar <i>geometry</i> per rarity.</div></div>
            <div class="hpgrid">
              <span class="hph">On</span><span class="hph">Rarity</span><span class="hph">Width</span><span class="hph">Border</span><span class="hph">Thick</span>
              <input type="checkbox" data-set="hpBarNormal">
              <span class="hpr">Normal</span>
              <input class="numin" type="number" step="1" min="4" data-hp="widthNormal">
              <input type="color" class="i-color" data-hpcolor="borderColorNormal">
              <input class="numin" type="number" step="0.5" min="0" max="20" data-hp="borderNormal">
              <input type="checkbox" data-set="hpBarMagic">
              <span class="hpr" style="color:var(--magic)">Magic</span>
              <input class="numin" type="number" step="1" min="4" data-hp="widthMagic">
              <input type="color" class="i-color" data-hpcolor="borderColorMagic">
              <input class="numin" type="number" step="0.5" min="0" max="20" data-hp="borderMagic">
              <input type="checkbox" data-set="hpBarRare">
              <span class="hpr" style="color:var(--rare)">Rare</span>
              <input class="numin" type="number" step="1" min="4" data-hp="widthRare">
              <input type="color" class="i-color" data-hpcolor="borderColorRare">
              <input class="numin" type="number" step="0.5" min="0" max="20" data-hp="borderRare">
              <input type="checkbox" data-set="hpBarUnique">
              <span class="hpr" style="color:var(--unique)">Unique</span>
              <input class="numin" type="number" step="1" min="4" data-hp="widthUnique">
              <input type="color" class="i-color" data-hpcolor="borderColorUnique">
              <input class="numin" type="number" step="0.5" min="0" max="20" data-hp="borderUnique">
            </div>
            <div class="hpshared">
              <label>Height<input class="numin" type="number" step="1" min="1" max="30" data-hp="height"></label>
              <label>Offset X<input class="numin" type="number" step="1" data-hp="offsetX"></label>
              <label>Offset Y<input class="numin" type="number" step="1" data-hp="offsetY"></label>
            </div>
            <div class="row"><div class="rl hint-row">Bar fill follows the monster icon color; set border color &amp; thickness per rarity (thickness 0 = no border). Offset Y negative = above the mob.</div></div>
          </div>
          <div class="card">
            <h3>Minions <span class="tag">&middot; spawned</span></h3>
            <div class="row"><div class="rl">Show minion HUD<small>count of each summon type, with the lowest HP bar above the name</small></div>
              <label class="sw"><input type="checkbox" data-minionb="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Corner</div><select class="numin selin" data-minions="corner">
              <option value="TopLeft">Top left</option><option value="TopRight">Top right</option>
              <option value="BottomLeft">Bottom left</option><option value="BottomRight">Bottom right</option>
            </select></div>
            <div class="row"><div class="rl">Layout</div><select class="numin selin" data-minions="layout">
              <option value="CountName">Large count, bar above name</option>
              <option value="NameCount">Name, count on right</option>
            </select></div>
            <div class="hpshared">
              <label>Offset X<input class="numin" type="number" step="1" min="-400" max="400" data-minion="offsetX"></label>
              <label>Offset Y<input class="numin" type="number" step="1" min="-400" max="400" data-minion="offsetY"></label>
              <label>Size<input class="numin" type="number" step="0.1" min="0.6" max="2.5" data-minion="size"></label>
            </div>
            <div class="hpshared">
              <label>Max types<input class="numin" type="number" step="1" min="0" max="20" data-minion="lowestCount"></label>
              <label>Low HP %<input class="numin" type="number" step="1" min="1" max="100" data-minion="lowHpPct"></label>
              <label>Bar width<input class="numin" type="number" step="1" min="40" max="400" data-minion="barWidth"></label>
              <label>Bar thickness<input class="numin" type="number" step="1" min="2" max="32" data-minion="barHeight"></label>
              <label>Row spacing<input class="numin" type="number" step="1" min="0" max="40" data-minion="rowSpacing"></label>
            </div>
            <div class="hpshared">
              <label>Count size<input class="numin" type="number" step="1" min="12" max="64" data-minion="countSize"></label>
              <label>Count color<input type="color" class="i-color" data-minionc="countColor"></label>
              <label>Text color<input type="color" class="i-color" data-minionc="textColor"></label>
              <label>Background<input type="color" class="i-color" data-minionc="backgroundColor"></label>
              <label>BG opacity<input class="numin" type="number" step="0.05" min="0" max="1" data-minion="backgroundOpacity"></label>
            </div>
            <div class="row"><div class="rl">Show minion icons<small>in-game skill icon to the left of each minion count</small></div>
              <label class="sw"><input type="checkbox" data-minionb="showIcons"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Order by skill slot<small>sort minions by Skills-panel slot order; minions without a skill slot go at the bottom</small></div>
              <label class="sw"><input type="checkbox" data-minionb="orderBySkillSlot"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Show percent</div>
              <label class="sw"><input type="checkbox" data-minionb="showPercent"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Show current / max</div>
              <label class="sw"><input type="checkbox" data-minionb="showValues"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Keep dead types<small>leave a type on the list at 0, in red, after the last one dies</small></div>
              <label class="sw"><input type="checkbox" data-minionb="keepDead"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Per-row background cards<small>draw a separate background box behind each minion row instead of one panel</small></div>
              <label class="sw"><input type="checkbox" data-minionb="rowCards"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Text shadow &amp; bar border<small>1px dark drop-shadow behind counts/names and thin dark border around HP bars</small></div>
              <label class="sw"><input type="checkbox" data-minionb="textShadow"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Row divider lines<small>faint horizontal separator line between minion rows</small></div>
              <label class="sw"><input type="checkbox" data-minionb="rowDividers"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide on inventory<small>hide the minion HUD while the inventory is open</small></div>
              <label class="sw"><input type="checkbox" data-minionb="hideOnInventory"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide on ritual<small>hide the minion HUD while the ritual favours shop is open</small></div>
              <label class="sw"><input type="checkbox" data-minionb="hideOnRitual"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide on left panel<small>hide whenever any left-side panel is open (Stash, Character, Social, Vendor, etc.)</small></div>
              <label class="sw"><input type="checkbox" data-minionb="hideOnLeftPanel"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide on right panel<small>hide whenever any right-side panel is open (Inventory, Skills, etc.)</small></div>
              <label class="sw"><input type="checkbox" data-minionb="hideOnRightPanel"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide on fullscreen panel<small>hide whenever any fullscreen or large panel is open (Passive Tree, Market, World Map, etc.)</small></div>
              <label class="sw"><input type="checkbox" data-minionb="hideOnFullscreenPanel"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl hint-row">Each row is one minion type, including spectres. Skill effects such as curse zones are left out. The list keeps first-seen order. The default layout puts a large count on the left, with the HP bar above the name on the right. The bar is the lowest HP of that type. Max types 0 shows every type. Bars turn red at or below Low HP %.</div></div>
          </div>
          <div class="card">
            <h3>Character Stats <span class="tag">&middot; XP, stats &amp; gold</span></h3>
            <div class="row"><div class="rl">Show character stats HUD<small>level/XP/rate/kills/time, gold + area gain, defenses &amp; resistances</small></div>
              <label class="sw"><input type="checkbox" data-csb="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="hpshared">
              <label>Pos X<input class="numin" type="number" step="1" min="0" max="7680" data-cs="posX"></label>
              <label>Pos Y<input class="numin" type="number" step="1" min="0" max="4320" data-cs="posY"></label>
              <label>Font size<input class="numin" type="number" step="1" min="8" max="32" data-cs="fontSize"></label>
              <label>Column gap<input class="numin" type="number" step="1" min="0" max="300" data-cs="columnGap"></label>
            </div>
            <div class="row"><div class="rl">Background box</div>
              <label class="sw"><input type="checkbox" data-csb="showBackground"><span class="track"></span><span class="knob"></span></label></div>
            <div class="hpshared">
              <label>Background<input type="color" class="i-color" data-csc="backgroundColor"></label>
              <label>BG opacity<input class="numin" type="number" step="0.05" min="0" max="1" data-cs="backgroundOpacity"></label>
            </div>
            <div class="row"><div class="rl">Text shadow<small>1px dark drop-shadow behind stat lines for readability</small></div>
              <label class="sw"><input type="checkbox" data-csb="textShadow"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide when panels open<small>hide while inventory, stash, ritual, or other UI panels are open</small></div>
              <label class="sw"><input type="checkbox" data-csb="hideOnPanels"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Level, XP, kills &amp; area time</div>
              <span class="trow-ctl">
                <input type="color" class="i-color" data-csc="levelColor">
                <label class="sw"><input type="checkbox" data-csb="showLevel"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Gold &amp; gold gained in area</div>
              <span class="trow-ctl">
                <input type="color" class="i-color" data-csc="goldColor">
                <label class="sw"><input type="checkbox" data-csb="showGold"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Defenses<small>Armour (PDR%), Evasion (Evade%), Block%</small></div>
              <label class="sw"><input type="checkbox" data-csb="showDefenses"><span class="track"></span><span class="knob"></span></label></div>
            <div class="hpshared">
              <label>Armour<input type="color" class="i-color" data-csc="armorColor"></label>
              <label>Evasion<input type="color" class="i-color" data-csc="evasionColor"></label>
              <label>Block<input type="color" class="i-color" data-csc="blockColor"></label>
            </div>
            <div class="row"><div class="rl">Resistances<small>Fire, Cold, Lightning, Chaos with over/under-cap diff</small></div>
              <label class="sw"><input type="checkbox" data-csb="showResistances"><span class="track"></span><span class="knob"></span></label></div>
            <div class="hpshared">
              <label>Fire<input type="color" class="i-color" data-csc="fireColor"></label>
              <label>Cold<input type="color" class="i-color" data-csc="coldColor"></label>
              <label>Lightning<input type="color" class="i-color" data-csc="lightningColor"></label>
              <label>Chaos<input type="color" class="i-color" data-csc="chaosColor"></label>
            </div>
            <div class="row"><div class="rl">Regeneration<small>Life, Energy Shield &amp; Mana per second</small></div>
              <label class="sw"><input type="checkbox" data-csb="showRegen"><span class="track"></span><span class="knob"></span></label></div>
            <div class="hpshared">
              <label>Life<input type="color" class="i-color" data-csc="lifeRegenColor"></label>
              <label>ES<input type="color" class="i-color" data-csc="esRegenColor"></label>
              <label>Mana<input type="color" class="i-color" data-csc="manaRegenColor"></label>
            </div>
            <div class="row"><div class="rl hint-row">Area XP, kills, time, and gold gain reset automatically when entering a new area. Position is top-left in overlay window pixels (clamped inside the screen).</div></div>
          </div>
          <div class="card">
            <h3>Terrain <span class="tag">&middot; walkable overlay</span></h3>
            <div class="row"><div class="rl">Interior fill<small>wash over walkable cells</small></div>
              <span class="trow-ctl">
                <input type="color" class="i-color" data-tcolor="interiorColor">
                <input type="range" class="op" min="0" max="100" data-topacity="interiorOpacity">
                <span class="opv" data-topv="interiorOpacity">—</span></span></div>
            <div class="row"><div class="rl" style="color:var(--poi)">Wall edge<small>outlines around rooms</small></div>
              <span class="trow-ctl">
                <input type="color" class="i-color" data-tcolor="edgeColor">
                <input type="range" class="op" min="0" max="100" data-topacity="edgeOpacity">
                <span class="opv" data-topv="edgeOpacity">—</span></span></div>
            <div class="row"><div class="rl hint-row">Edits rebuild the terrain bitmap; use &ldquo;Show terrain&rdquo; above to hide it entirely.</div></div>
          </div>
          <div class="card">
            <h3>Map Calibration</h3>
            <div class="row"><div class="rl">Scale multiplier<small>projection scale of the map overlay</small></div>
              <input class="numin" type="number" step="0.01" data-set="scaleMul"></div>
            <div class="row"><div class="rl">Offset X</div><input class="numin" type="number" step="1" data-set="offX"></div>
            <div class="row"><div class="rl">Offset Y</div><input class="numin" type="number" step="1" data-set="offY"></div>
            <div class="row"><div class="rl hint-row">Adjust here &mdash; changes apply live (no in-game hotkeys).</div></div>
          </div>
          <div class="card">
            <h3>Auto-Flask</h3>
            <div class="row"><div class="rl">Life flask triggers on<small>which pool the life flask key watches &mdash; ES is ignored if your build has none</small></div>
              <select class="numin selin" data-set="lifeFlaskMode">
                <option value="Health">Health %</option>
                <option value="EnergyShield">Energy Shield %</option>
                <option value="Either">Either (HP or ES)</option>
              </select></div>
            <div class="row"><div class="rl">Life threshold %<small>tap life flask below this Life %</small></div>
              <input class="numin" type="number" step="1" min="0" max="100" data-set="lifeThresholdPct"></div>
            <div class="row"><div class="rl">ES threshold %<small>tap life flask below this Energy Shield % (ES / Either modes)</small></div>
              <input class="numin" type="number" step="1" min="0" max="100" data-set="esThresholdPct"></div>
            <div class="row"><div class="rl">Mana threshold %<small>tap mana flask below this Mana %</small></div>
              <input class="numin" type="number" step="1" min="0" max="100" data-set="manaThresholdPct"></div>
            <div class="row"><div class="rl">Life flask key</div>
              <input class="numin keyin" type="text" maxlength="1" data-set="lifeKey"></div>
            <div class="row"><div class="rl">Mana flask key</div>
              <input class="numin keyin" type="text" maxlength="1" data-set="manaKey"></div>
            <div class="row"><div class="rl">Life cooldown<small>min ms between life taps</small></div>
              <input class="numin" type="number" step="100" min="0" data-set="lifeCooldownMs"></div>
            <div class="row"><div class="rl">Mana cooldown<small>min ms between mana taps</small></div>
              <input class="numin" type="number" step="100" min="0" data-set="manaCooldownMs"></div>
            <div class="row"><div class="rl hint-row">F8 toggles auto-flask in-game. Status: <span id="flaskState">&mdash;</span></div></div>
          </div>
        </div>
        <div style="margin-top:18px; height:14px"><span class="saved" id="savedMsg">&#10003; saved to config</span></div>
      </section>

      <section class="view" data-view="value" hidden>
        <div class="qbar" data-qbar="value">
          <div class="qbar-wrap">
            <input type="search" id="valSearch" placeholder="Instant search Item Value… (space=AND  |=OR  !=NOT  &quot;phrase&quot;  *  &lt;group&gt;  ww:  regex:)" autocomplete="off">
            <button type="button" class="qbar-clr" data-qclr hidden title="Clear search (Esc)">&times;</button>
          </div>
          <span class="qbar-cnt" data-qcnt hidden></span>
          <button type="button" class="chip qbar-helpbtn" data-qhelpbtn title="Search syntax (voidtools Everything-style)">?</button>
          <div class="qbar-help" data-qhelp hidden>
            <b>Everything-style search:</b>
            <code>a b</code> AND &middot; <code>a | b</code> OR (higher precedence) &middot; <code>!term</code> NOT &middot;
            <code>"exact phrase"</code> &middot; <code>*</code> / <code>?</code> wildcards &middot; <code>&lt;a b&gt;</code> or <code>(a b)</code> group &middot;
            <code>ww:</code> whole word &middot; <code>case:</code> case-sensitive &middot; <code>exact:</code> exact &middot;
            <code>startwith:</code> / <code>endwith:</code> &middot; <code>regex:</code> regex
          </div>
        </div>
        <div id="valEmpty" class="q-empty" hidden>No Item Value settings or rules match this search.</div>
        <div class="panel-grid">
          <!-- Shared pricing config: applies to BOTH the ground overlay and the hover chip. -->
          <div class="card" style="grid-column:1/-1">
            <h3>General Pricing <span class="tag">&middot; poe.ninja</span></h3>
            <div class="row"><div class="rl hint-row">These apply to <b>everything priced</b> below &mdash; ground loot, hover, monolith &amp; ritual rewards. Prices come from poe.ninja for the detected league.</div></div>
            <div class="row"><div class="rl">Price league<small>leave blank to auto-detect your league (HC/SC/Standard) from the game</small></div>
              <input class="numin" type="text" id="giLeague" data-gi="league" placeholder="auto-detect" style="width:200px"></div>
            <div class="row"><div class="rl">Low-listing warning<small>flag a price backed by fewer than N live listings with a &ldquo;?&rdquo; (possible mislisting). 0 = never flag</small></div>
              <input class="numin" type="number" step="1" min="0" data-gi="minQuantity"></div>
            <div class="row"><div class="rl hint-row">Pricing status: <span id="priceStatus" style="color:var(--ink-dim)">&mdash;</span></div></div>
          </div>

          <!-- Ground loot value labels. -->
          <div class="card">
            <h3>Ground Loot</h3>
            <div class="row"><div class="rl">Show ground loot value<small>draw a value label over dropped items on the map</small></div>
              <label class="sw"><input type="checkbox" data-gi="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl hint-row">Show a label for these categories:</div></div>
            <div class="chips" id="giCats">
              <span class="chip" data-gicat="Uniques">Uniques</span>
              <span class="chip" data-gicat="Currency">Currency</span>
              <span class="chip" data-gicat="Forgemarks">Forgemarks</span>
              <span class="chip" data-gicat="Runes">Runes</span>
              <span class="chip" data-gicat="SoulCores">Soul Cores</span>
              <span class="chip" data-gicat="UncutGems">Uncut Gems</span>
              <span class="chip" data-gicat="Essences">Essences</span>
              <span class="chip" data-gicat="Fragments">Fragments</span>
              <span class="chip" data-gicat="Tablets">Tablets</span>
              <span class="chip" data-gicat="Delirium">Delirium</span>
              <span class="chip" data-gicat="Idols">Idols</span>
              <span class="chip" data-gicat="Abyss">Abyss</span>
              <span class="chip" data-gicat="Ritual">Ritual</span>
              <span class="chip" data-gicat="Breach">Breach</span>
              <span class="chip" data-gicat="Expedition">Expedition</span>
            </div>
            <div class="row"><div class="rl hint-row">Minimum value to show, per bucket (Ex) &mdash; drops below the floor are hidden:</div></div>
            <div class="row"><div class="rl">Uniques min<small>hide uniques under this (Ex)</small></div>
              <input class="numin" type="number" step="0.1" min="0" data-gi="uniqueMinEx"></div>
            <div class="row"><div class="rl">Currency min<small>hide currency under this (Ex)</small></div>
              <input class="numin" type="number" step="0.1" min="0" data-gi="currencyMinEx"></div>
            <div class="row"><div class="rl">Other min<small>runes / essences / fragments / … (Ex)</small></div>
              <input class="numin" type="number" step="0.1" min="0" data-gi="otherMinEx"></div>
            <div class="row"><div class="rl">Highlight threshold<small>border/emphasis at or above this value (Ex)</small></div>
              <input class="numin" type="number" step="1" min="0" data-gi="highlightMinEx"></div>
            <div class="row"><div class="rl">Currency-relative price colours<small>gray, green, yellow, cyan and magenta using Chaos and Divine exchange rates</small></div>
              <label class="sw"><input type="checkbox" data-gi="useCurrencyPriceTiers"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl hint-row">Unidentified uniques reveal their NAME + value; everything else (identified uniques, currency, runes, essences, …) shows the value only.</div></div>
          </div>

          <!-- Hover price chip (any item UI). -->
          <div class="card">
            <h3>Vendor &amp; stash highlights</h3>
            <div class="row"><div class="rl">Enable item highlights<small>show matching item borders in vendor and stash grids</small></div>
              <label class="sw"><input type="checkbox" data-ih="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Vendor</div><label class="sw"><input type="checkbox" data-ih="highlightNpc"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Stash</div><label class="sw"><input type="checkbox" data-ih="highlightStash"><span class="track"></span><span class="knob"></span></label></div>
            <div id="ihRules"></div>
            <button type="button" class="chip" id="ihAdd">+ Add highlight rule</button>
          </div>
          <div class="card">
            <h3>Rare gear build fit</h3>
            <div class="row"><div class="rl">Show build fit on hover<small>estimate how well rolled affixes suit bundled community build profiles</small></div>
              <label class="sw"><input type="checkbox" data-rare="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Candidate score</div><input class="numin" type="number" min="1" max="30" step="0.5" data-rare="minScore"></div>
            <div class="row"><div class="rl">Flag high-level unidentified bases</div><label class="sw"><input type="checkbox" data-rare="unidTopBases"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Minimum item level</div><input class="numin" type="number" min="1" max="100" step="1" data-rare="unidMinItemLevel"></div>
          </div>
          <div class="card">
            <h3>On Hover</h3>
            <div class="row"><div class="rl">Show item value on hover<small>a price chip beside the game tooltip in inventory / stash / vendor / reward UIs</small></div>
              <label class="sw"><input type="checkbox" data-hv="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Gear inspection<small>Show item level, sockets and rolled explicit mods on hover (experimental)</small></div>
              <label class="sw"><input type="checkbox" data-hv="showItemInspection"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Highlight threshold<small>emphasize the chip at or above this (stack) value (Ex)</small></div>
              <input class="numin" type="number" step="1" min="0" data-hv="highlightMinEx"></div>
            <div class="row"><div class="rl hint-row">Hovering is explicit intent, so this ignores the ground category toggles &amp; value floors &mdash; any priced item shows. Stacks show the per-unit price and the stack total.</div></div>
          </div>

          <div class="card">
            <h3>Stash &amp; Inventory Value</h3>
            <div class="row"><div class="rl">Enabled<small>estimate the value of visible stash items and backpack contents</small></div>
              <label class="sw"><input type="checkbox" data-sv="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Value on each item</div><label class="sw"><input type="checkbox" data-sv="showSlotLabels"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Totals and top items</div><label class="sw"><input type="checkbox" data-sv="showPanel"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Include inventory</div><label class="sw"><input type="checkbox" data-sv="includeInventory"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Minimum label value (Ex)</div><input class="numin" type="number" step="0.1" min="0" data-sv="minLabelEx"></div>
            <div class="row"><div class="rl">Highlight threshold (Ex)</div><input class="numin" type="number" step="1" min="0" data-sv="highlightMinEx"></div>
            <div class="row"><div class="rl">Top items</div><input class="numin" type="number" step="1" min="1" max="15" data-sv="topCount"></div>
            <div class="row"><div class="rl hint-row">Totals cover the visible items of the open tab. A partial read is marked in the panel. Click its title to collapse it.</div></div>
          </div>

          <!-- Monolith (expedition) reward overlay — a value/pricing feature, grouped here. -->
          <div class="card">
            <h3>Monolith Rewards <span class="tag">&middot; expedition</span></h3>
            <div class="row"><div class="rl">Enabled<small>Read and price runeshape rewards using the recovered 1.0 rune layout. Unknown anchors produce no predictions.</small></div>
              <label class="sw"><input type="checkbox" data-mono="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Min value to show / auto-path<small>hide the monolith entirely (icon, panel, auto-nav) below this (Ex). 0 = show every monolith</small></div>
              <input class="numin" type="number" step="1" min="0" data-mono="minValueEx"></div>
            <div class="row"><div class="rl">Highlight threshold<small>green value tier at or above this (Ex)</small></div>
              <input class="numin" type="number" step="1" min="0" data-mono="highlightMinEx"></div>
            <div class="row"><div class="rl">Hide collected<small>drop monoliths whose reward was already claimed</small></div>
              <label class="sw"><input type="checkbox" data-mono="hideCollected"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Show reward panel<small>the in-overlay nearby-monolith reward list</small></div>
              <label class="sw"><input type="checkbox" data-mono="showPanel"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Show map label<small>draw value + top reward at the icon</small></div>
              <label class="sw"><input type="checkbox" data-mono="showMapLabel"><span class="track"></span><span class="knob"></span></label></div>
          </div>

          <!-- Currency Exchange depth panel — value/pricing feature, grouped here. -->
          <div class="card">
            <h3>Currency Exchange <span class="tag">&middot; Kalguur market</span></h3>
            <div class="row"><div class="rl">Enabled<small>show the order-book depth panel when the exchange is open</small></div>
              <label class="sw"><input type="checkbox" data-ce="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Max rows<small>ladder rows to show per side</small></div>
              <input class="numin" type="number" step="1" min="1" max="64" data-ce="maxRows"></div>
            <div class="row"><div class="rl hint-row">The exchange guide shows I Want per I Have, available stock and an estimated fill for whole lots.</div></div>
          </div>
        </div>
        <div style="margin-top:18px; height:14px"><span class="saved" id="savedMsg2">&#10003; saved to config</span></div>
      </section>

      <section class="view" data-view="automation" hidden>
        <div class="panel-grid">
          <div class="card" style="grid-column:1/-1">
            <h3 style="display:flex;align-items:center;justify-content:space-between;flex-wrap:wrap;gap:8px">
              <span>Skill Automation <span class="tag">&middot; hotbar skills + composable conditions</span></span>
              <span style="display:flex;align-items:center;gap:8px">
                <span class="auto-badge off" id="autoGlobalBadge">OFF</span>
                <button class="auto-btn" id="autoKillBtn" title="Master kill-switch (also bound to F8 in-game)">F8 Kill-Switch</button>
              </span>
            </h3>
            <div class="row"><div class="rl">Enable skill automation<small>Opt-in; foreground-gated, in-game &amp; alive only, auto-pauses when paused or chat is open. Shares the <b>F8</b> kill-switch with Auto-Flask.</small></div>
              <label class="sw"><input type="checkbox" id="autoEnabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Pause when panels open<small>Halt firing while Inventory, Stash, Ritual, Passive Tree, or other game panels are open</small></div>
              <label class="sw"><input type="checkbox" id="autoPausePanels"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Allow in Hideout / Town<small>Keep off to prevent accidental casts while standing in Hideout or Town</small></div>
              <label class="sw"><input type="checkbox" id="autoAllowTown"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Global tap spacing (ms)<small>Minimum delay between any two automated skill presses so inputs never collide</small></div>
              <input class="numin" type="number" step="25" min="50" max="5000" id="autoSpacing"></div>
          </div>

          <div class="card" style="grid-column:1/-1">
            <h3>Live Hotbar <span class="tag" id="autoHotbarTag">&middot; scanning&hellip;</span></h3>
            <div class="row"><div class="rl hint-row">Skills currently bound on your character&rsquo;s hotbar (auto-detected from memory with their exact keybinds &amp; cooldown state). If a rule&rsquo;s skill is swapped off the bar, that rule automatically pauses until it&rsquo;s back.</div></div>
            <div id="autoHotbarStrip" class="auto-hotbar"></div>
            <details id="autoBuffDetails" style="margin-top:12px">
              <summary style="cursor:pointer;font-size:12px;color:var(--muted)">Buffs Seen This Session (<span id="autoBuffCount">0</span>) &mdash; most recent first; closes/reopens to refresh, click to copy</summary>
              <div id="autoBuffStrip" class="auto-buffs"></div>
            </details>
            <datalist id="autoBuffList"></datalist>
          </div>

          <div class="card" style="grid-column:1/-1">
            <h3 style="display:flex;align-items:center;justify-content:space-between;flex-wrap:wrap;gap:8px">
              <span>Skill Rules <span class="tag">&middot; evaluated top-to-bottom</span></span>
              <span style="display:flex;flex-wrap:wrap;gap:6px">
                <button class="auto-btn" id="autoAddRule">+ Add Rule</button>
                <button class="auto-btn" id="autoPresetEs">+ Preset: ES &lt; 50%</button>
                <button class="auto-btn" id="autoPresetUnique">+ Preset: Unique Nearby</button>
                <button class="auto-btn" id="autoPresetBuff">+ Preset: Keep Buff Up</button>
              </span>
            </h3>
            <div style="display:flex;flex-wrap:wrap;align-items:center;gap:8px;padding:8px 10px;margin:8px 0 6px;border:1px solid var(--border);border-radius:8px;background:rgba(255,255,255,.025);font-size:12px">
              <span style="opacity:.75;font-weight:600">Profile:</span>
              <select id="autoProfileSel" style="min-width:190px;background:var(--bg);color:var(--text);border:1px solid var(--border);border-radius:5px;padding:4px 7px;font-size:12px"></select>
              <input type="text" id="autoProfileName" placeholder="Profile name" style="width:165px;background:var(--bg);color:var(--text);border:1px solid var(--border);border-radius:5px;padding:4px 7px;font-size:12px" title="Rename the active profile">
              <button class="auto-btn" id="autoProfileNew">+ New</button>
              <button class="auto-btn" id="autoProfileDup" title="Clone the active profile">Duplicate</button>
              <button class="auto-btn danger" id="autoProfileDel" title="Delete the active profile">Delete</button>
              <span id="autoProfileCharNote" style="margin-left:auto;font-size:11px;color:var(--muted)"></span>
            </div>
            <div id="autoRulesList"></div>
          </div>

          <div class="card" style="grid-column:1/-1">
            <h3>Recent Activity <span class="tag">&middot; last 16 automated skill casts</span></h3>
            <div id="autoFireLog" style="font-size:12px;color:var(--muted);margin-top:6px">No automated casts yet.</div>
          </div>
        </div>
        <div style="margin-top:18px; height:14px"><span class="saved" id="savedMsgAuto">&#10003; saved to config</span></div>
      </section>

    </main>
  </div>
</div>

<script>
const $ = s => document.querySelector(s);
const $$ = s => [...document.querySelectorAll(s)];
let state=null, zone=null;
let activeTab='filters';
let atlasData=null, atlasView='region', atlasSel=new Set(), atlasHl=null, atlasNav=null, atlasArrow=null, atlasHlSelOnly=false, atlasGroup='all';

/* ── tabs ── */
$$('.tab').forEach(t=>t.onclick=()=>{
  activeTab=t.dataset.tab;
  $$('.tab').forEach(x=>x.classList.toggle('on',x===t));
  $$('.view').forEach(v=>v.hidden = v.dataset.view!==activeTab);
  if(activeTab==='settings') loadSettings();
  if(activeTab==='value'){ loadSettings(); pollPrices(); }
  if(activeTab==='filters') loadFilters();
  if(activeTab==='landmarks') loadLandmarks();
  if(activeTab==='atlas'){ if(!atlasData) loadAtlas(); else renderAtlas(); }
  if(activeTab==='expedition') pollExpedition(true);
  if(activeTab==='automation') pollAutomation(true);
});

/* ── polling (left rail vitals/zone/census) ── */
async function getJSON(u){ const r=await fetch(u,{cache:'no-store'}); if(!r.ok) throw 0; return r.json(); }
function setConn(live){ $('#conn').classList.toggle('live',live); $('#connTxt').textContent = live?'live':'offline'; }

async function tick(){
  try{
    state = await getJSON('/state');
    setConn(true);
    try{ zone = await getJSON('/api/zone'); }catch(e){ zone=null; }
    renderState();
    if(activeTab==='value') pollPrices();   // keep the league/status live (prices load a few s after launch)
    if(activeTab==='expedition') pollExpedition(false);
    if(activeTab==='automation') pollAutomation(false);
    if(activeTab==='settings') pollAutoRadar();
  }catch(e){ setConn(false); }
}

/* ── settings tab (writes radar/visual + flask via the loopback-gated /api/settings) ── */
async function loadSettings(){
  try{
    const s = await getJSON('/api/settings');
    $$('[data-set]').forEach(el=>{
      const k=el.dataset.set;
      if(el.type==='checkbox') el.checked=!!s[k];
      else if(el.classList.contains('keyin')) el.value=vkToChar(s[k]);
      else if(s[k]!==undefined) el.value=s[k];
    });
    hpBars = s.hpBars || null;
    terrain = s.terrain || null;
    gi = s.groundItems || {};
    hover = s.hoverPrice || {};
    sv = s.stashValue || {};
    mono = s.monoliths || {};
    ce = s.currencyExchange || {};
    ih = s.itemHighlight || null;
    rare = s.rareScoring || null;
    renderAutoRadar(s.autoRadar);
    minions = s.minions || null;
    charStats = s.characterStats || null;
    renderHpBars(); renderMinions(); renderCharStats(); renderTerrain(); renderGround(); renderHover(); renderStashValue(); renderMono(); renderExchange(); renderItemHighlights(); renderRareScoring();
  }catch(e){}
}

let autoRadarSave=Promise.resolve(), autoRadarPending=0, autoRadarPollAt=0;
function pollAutoRadar(){
  if(autoRadarPending||Date.now()<autoRadarPollAt) return;
  autoRadarPollAt=Date.now()+2000;
  getJSON('/api/settings').then(s=>renderAutoRadar(s.autoRadar)).catch(()=>{});
}
function renderAutoRadar(settings){
  if(!settings||autoRadarPending) return;
  $$('[data-ar]').forEach(el=>{
    const key=el.dataset.ar;
    el.checked=!!settings[key];
    el.onchange=()=>{
      const value=el.checked;
      autoRadarPending++;
      autoRadarSave=autoRadarSave.then(()=>saveSetting('autoRadar',{[key]:value})).finally(()=>autoRadarPending--);
    };
  });
}

/* ── ground-item pricing (nested object: POST the whole {groundItems}) ── */
let gi = null;
function renderGround(){
  if(!gi) return;
  $$('[data-gi]').forEach(el=>{
    const k=el.dataset.gi;
    if(el.type==='checkbox') el.checked=!!gi[k];
    else if(gi[k]!==undefined && gi[k]!==null) el.value=gi[k];
  });
  const cats=new Set((gi.categories||[]).map(c=>(c||'').toLowerCase()));
  $$('#giCats .chip').forEach(c=>c.classList.toggle('on', cats.has(c.dataset.gicat.toLowerCase())));
}
function saveGround(){ if(gi) saveSetting('groundItems', gi); }
function wireGround(){
  $$('[data-gi]').forEach(el=>{
    const k=el.dataset.gi;
    if(el.type==='checkbox') el.onchange=()=>{ gi=gi||{}; gi[k]=el.checked; saveGround(); };
    else if(el.type==='text') el.onchange=()=>{ gi=gi||{}; gi[k]=el.value.trim(); saveGround(); };
    else el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)){ gi=gi||{}; gi[k]=v; saveGround(); } };
  });
  $$('#giCats .chip').forEach(c=>c.onclick=()=>{
    c.classList.toggle('on');
    gi=gi||{};
    gi.categories=$$('#giCats .chip.on').map(x=>x.dataset.gicat);
    saveGround();
  });
}
/* ── hover price chip (nested object: POST the whole {hoverPrice}) ── */
let ih=null;
let rare=null;
function renderRareScoring(){
  if(!rare) return;
  $$('[data-rare]').forEach(el=>{
    const k=el.dataset.rare;
    if(el.type==='checkbox') el.checked=!!rare[k]; else el.value=rare[k];
    el.onchange=()=>{rare[k]=el.type==='checkbox'?el.checked:parseFloat(el.value)||1;saveSetting('rareScoring',rare);};
  });
}
function saveItemHighlights(){ if(ih) saveSetting('itemHighlight',ih); }
function renderItemHighlights(){
  if(!ih) return;
  $$('[data-ih]').forEach(el=>{el.checked=!!ih[el.dataset.ih];el.onchange=()=>{ih[el.dataset.ih]=el.checked;saveItemHighlights();};});
  const list=$('#ihRules'); if(!list) return;
  list.innerHTML=(ih.rules||[]).map((r,i)=>`<div class="mechrow" data-i="${i}">
    <div class="top"><label class="sw"><input type="checkbox" data-ihr="enabled"${r.enabled?' checked':''}><span class="track"></span><span class="knob"></span></label>
      <input class="mname" data-ihr="name" value="${esc(r.name)}" aria-label="Rule name"><input type="color" data-ihr="color" value="${esc(r.color)}"><button type="button" class="chip ih-delete">×</button></div>
    <div class="row"><div class="rl">Panel / badge</div><select data-ihr="scope">${['Both','Npc','Stash'].map(s=>`<option${r.scope===s?' selected':''}>${s}</option>`).join('')}</select><input class="mname" data-ihr="badge" value="${esc(r.badge)}" aria-label="Badge"></div>
    <input class="matchin" data-ihr="itemTypes" value="${esc((r.itemTypes||[]).join(', '))}" placeholder="Item types, comma-separated (any if blank)">
    <input class="matchin" data-ihr="rarities" value="${esc((r.rarities||[]).join(', '))}" placeholder="Rarities (Normal, Magic, Rare, Unique)">
    <input class="matchin" data-ihr="modClauses" value="${esc((r.modClauses||[]).join(', '))}" placeholder="Mods: Life>=25+Resistance>=10, Spirit>=10">
    <div class="row"><div class="rl">Minimum sockets</div><input class="numin" type="number" min="0" max="6" data-ihr="minSockets" value="${r.minSockets||0}"></div>
    </div>`).join('');
  $$('#ihRules .mechrow').forEach(row=>{
    const r=ih.rules[+row.dataset.i];
    row.querySelectorAll('[data-ihr]').forEach(el=>el.onchange=()=>{
      const k=el.dataset.ihr;
      if(el.type==='checkbox') r[k]=el.checked;
      else if(el.type==='number') r[k]=Math.max(0,Math.min(6,parseInt(el.value,10)||0));
      else if(['itemTypes','rarities','modClauses'].includes(k)) r[k]=el.value.split(',').map(s=>s.trim()).filter(Boolean);
      else r[k]=el.value;
      saveItemHighlights();
    });
    row.querySelector('.ih-delete').onclick=()=>{ih.rules.splice(+row.dataset.i,1);renderItemHighlights();saveItemHighlights();};
  });
  $('#ihAdd').onclick=()=>{
    ih.rules=ih.rules||[]; if(ih.rules.length>=32) return;
    ih.rules.push({id:'rule-'+Date.now(),name:'New rule',badge:'Item',scope:'Both',enabled:true,color:'#ffd926',itemTypes:[],rarities:[],modClauses:[],minSockets:0});
    renderItemHighlights();saveItemHighlights();
  };
  applyCardSearch('value');
}
let hover = null;
function renderHover(){
  if(!hover) return;
  $$('[data-hv]').forEach(el=>{
    const k=el.dataset.hv;
    if(el.type==='checkbox') el.checked=!!hover[k];
    else if(hover[k]!==undefined && hover[k]!==null) el.value=hover[k];
  });
}
function saveHover(){ if(hover) saveSetting('hoverPrice', hover); }
function wireHover(){
  $$('[data-hv]').forEach(el=>{
    const k=el.dataset.hv;
    if(el.type==='checkbox') el.onchange=()=>{ hover=hover||{}; hover[k]=el.checked; saveHover(); };
    else el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)){ hover=hover||{}; hover[k]=v; saveHover(); } };
  });
}
let sv = null;
function renderStashValue(){
  if(!sv) return;
  $$('[data-sv]').forEach(el=>{
    const key=el.dataset.sv;
    if(el.type==='checkbox') el.checked=!!sv[key];
    else if(sv[key]!==undefined) el.value=sv[key];
  });
}
function wireStashValue(){
  $$('[data-sv]').forEach(el=>el.addEventListener('change',()=>{
    if(!sv)return;
    const value=el.type==='checkbox'?el.checked:Number(el.value);
    if(el.type!=='checkbox'&&!Number.isFinite(value))return;
    sv[el.dataset.sv]=value;
    saveSetting('stashValue',sv);
  }));
}
/* ── live pricing status: shows the resolved league + load state, and uses the detected league as the
      placeholder in the (blank = auto-detect) league field so the user can see what auto-detect picked. ── */
async function pollPrices(){
  try{
    const p = await getJSON('/api/prices');
    const st = $('#priceStatus'); const lg = $('#giLeague');
    if(lg && p.league) lg.placeholder = p.league + ' (auto)';
    if(st){
      st.textContent = p.loaded
        ? `${p.league||'?'} — ${p.count||0} items loaded`
        : (p.status||'loading…');
      st.style.color = p.loaded ? 'var(--good, #3ddc97)' : 'var(--ink-dim)';
    }
  }catch(e){}
}
/* ── monolith (expedition) rewards (nested object: POST the whole {monoliths}) ── */
let mono = null;
function renderMono(){
  if(!mono) return;
  $$('[data-mono]').forEach(el=>{
    const k=el.dataset.mono;
    if(el.type==='checkbox') el.checked=!!mono[k];
    else if(mono[k]!==undefined && mono[k]!==null) el.value=mono[k];
  });
}
function saveMono(){ if(mono) saveSetting('monoliths', mono); }
function wireMono(){
  $$('[data-mono]').forEach(el=>{
    const k=el.dataset.mono;
    if(el.type==='checkbox') el.onchange=()=>{ mono=mono||{}; mono[k]=el.checked; saveMono(); };
    else el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)){ mono=mono||{}; mono[k]=v; saveMono(); } };
  });
}
/* ── currency exchange depth panel (nested object: POST the whole {currencyExchange}) ── */
let ce = null;
function renderExchange(){
  if(!ce) return;
  $$('[data-ce]').forEach(el=>{
    const k=el.dataset.ce;
    if(el.type==='checkbox') el.checked=!!ce[k];
    else if(ce[k]!==undefined && ce[k]!==null) el.value=ce[k];
  });
}
function saveExchange(){ if(ce) saveSetting('currencyExchange', ce); }
function wireExchange(){
  $$('[data-ce]').forEach(el=>{
    const k=el.dataset.ce;
    if(el.type==='checkbox') el.onchange=()=>{ ce=ce||{}; ce[k]=el.checked; saveExchange(); };
    else el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)){ ce=ce||{}; ce[k]=v; saveExchange(); } };
  });
}
async function saveSetting(key,val){
  try{
    await fetch('/api/settings',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({[key]:val})});
    // Flash every on-page "saved" indicator (one per tab) — only the visible tab's is seen.
    $$('.saved').forEach(m=>{ m.classList.add('show'); clearTimeout(m._t); m._t=setTimeout(()=>m.classList.remove('show'),1100); });
  }catch(e){}
}
function wireSettings(){
  $$('[data-set]').forEach(el=>{
    const k=el.dataset.set;
    if(el.type==='checkbox') el.onchange=()=>saveSetting(k,el.checked);
    else if(el.classList.contains('keyin')) el.onchange=()=>{ const vk=charToVk(el.value); if(vk) saveSetting(k,vk); el.value=vkToChar(vk); };
    else if(el.tagName==='SELECT') el.onchange=()=>saveSetting(k,el.value); // string value (e.g. flask mode)
    else el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)) saveSetting(k,v); };
  });
}
// Flask key inputs accept a single character ('1'-'9', letters) → Win32 VK (== ASCII of uppercase).
const charToVk = s => { const c=(s||'').trim().toUpperCase().charCodeAt(0); return isNaN(c)?0:c; };
const vkToChar = v => v ? String.fromCharCode(v) : '';

/* ── icon / HP-bar / mechanics editors (nested objects: POST the whole {styles}/{hpBars}) ── */
let styles=null, hpBars=null, terrain=null;
const ICON_KEYS=[
  ['monsterNormal','Monster · Normal'],['monsterMagic','Monster · Magic'],
  ['monsterRare','Monster · Rare'],['monsterUnique','Monster · Unique'],
  ['player','Player'],['npc','NPC'],['chestRare','Chest · Rare'],
  ['chestUnique','Chest · Unique'],['chestMagic','Chest · Magic'],['chestNormal','Chest · Normal'],['transition','Transition'],
  ['poi','Point of Interest'],['landmark','Landmark']];
const esc=s=>(s||'').replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;');
const pct=o=>Math.round((o==null?1:o)*100);

/* ── SVG icon library (served by /api/icons): drives both the in-page previews and the picker grid. ── */
let ICONS=[]; const ICONMAP={};
async function loadIcons(){
  try{ ICONS=await getJSON('/api/icons')||[]; }catch(e){ ICONS=[]; }
  for(const k in ICONMAP) delete ICONMAP[k];
  ICONS.forEach(d=>ICONMAP[(d.name||'').toLowerCase()]=d);
}
const iconDef=name=>ICONMAP[(name||'').toLowerCase()]||null;
function iconSvg(name,color){
  const d=iconDef(name); if(!d) return '';
  const c=color||'currentColor';
  return `<svg viewBox="${d.viewBox}" preserveAspectRatio="xMidYMid meet">`
    + (d.paths||[]).map(p=>`<path d="${esc(p)}" fill="${c}"/>`).join('') + `</svg>`;
}
function pickerHtml(name,color){
  const d=iconDef(name), nm=d?d.name:(name||'Circle');
  return `<span class="iconpick" data-val="${esc(nm)}"><span class="ipreview" style="color:${color||'var(--ink)'}">`
    + iconSvg(nm,color) + `</span><span class="ipname">${esc(nm)}</span><span class="ipcar">▼</span></span>`;
}
function refreshPicker(pk,name,color){
  const d=iconDef(name), nm=d?d.name:(name||'Circle');
  pk.dataset.val=nm;
  const pv=pk.querySelector('.ipreview'); pv.style.color=color||'var(--ink)'; pv.innerHTML=iconSvg(nm,color);
  pk.querySelector('.ipname').textContent=nm;
}
let _iconPop=null;
function ensureIconPop(){
  if(_iconPop) return _iconPop;
  _iconPop=document.createElement('div'); _iconPop.id='iconPop'; document.body.appendChild(_iconPop);
  document.addEventListener('mousedown',e=>{
    if(_iconPop.classList.contains('open') && !_iconPop.contains(e.target) && !e.target.closest('.iconpick')) _iconPop.classList.remove('open');
  });
  return _iconPop;
}
function openIconPicker(anchor,current,cb){
  const pop=ensureIconPop();
  pop.innerHTML='<div class="ipop-grid">'+ICONS.map(d=>
    `<div class="ipop-cell${d.name.toLowerCase()===(current||'').toLowerCase()?' sel':''}" data-n="${esc(d.name)}" title="${esc(d.name)}">`
    + iconSvg(d.name) + `<span class="cn">${esc(d.name)}</span></div>`).join('')+'</div>';
  pop.querySelectorAll('.ipop-cell').forEach(c=>c.onclick=()=>{ pop.classList.remove('open'); cb(c.dataset.n); });
  pop.classList.add('open');
  const r=anchor.getBoundingClientRect(), pw=pop.offsetWidth, ph=pop.offsetHeight;
  let left=Math.min(r.left, innerWidth-8-pw), top=r.bottom+4;
  if(top+ph>innerHeight-8) top=Math.max(8, r.top-4-ph);
  pop.style.left=Math.max(8,left)+'px'; pop.style.top=top+'px';
}
const saveStyles=()=>{ if(styles) saveSetting('styles',styles); };
const saveHpBars=()=>{ if(hpBars) saveSetting('hpBars',hpBars); };
let minions=null;
const saveMinions=()=>{ if(minions) saveSetting('minions',minions); };
function renderMinions(){
  if(!minions) return;
  $$('[data-minionb]').forEach(el=>{ el.checked=!!minions[el.dataset.minionb]; });
  $$('[data-minions]').forEach(el=>{ if(minions[el.dataset.minions]!==undefined) el.value=minions[el.dataset.minions]; });
  $$('[data-minion]').forEach(el=>{ if(minions[el.dataset.minion]!==undefined) el.value=minions[el.dataset.minion]; });
  $$('[data-minionc]').forEach(el=>{ el.value=minions[el.dataset.minionc]||'#ffffff'; });
}
function wireMinions(){
  $$('[data-minionb]').forEach(el=>{ el.onchange=()=>{ if(minions){ minions[el.dataset.minionb]=el.checked; saveMinions(); } }; });
  $$('[data-minions]').forEach(el=>{ el.onchange=()=>{ if(minions){ minions[el.dataset.minions]=el.value; saveMinions(); } }; });
  $$('[data-minion]').forEach(el=>{ el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)&&minions){ minions[el.dataset.minion]=v; saveMinions(); } }; });
  $$('[data-minionc]').forEach(el=>{ el.onchange=()=>{ if(minions){ minions[el.dataset.minionc]=el.value; saveMinions(); } }; });
}
let charStats=null;
const saveCharStats=()=>{ if(charStats) saveSetting('characterStats',charStats); };
function renderCharStats(){
  if(!charStats) return;
  $$('[data-csb]').forEach(el=>{ el.checked=!!charStats[el.dataset.csb]; });
  $$('[data-cs]').forEach(el=>{ if(charStats[el.dataset.cs]!==undefined) el.value=charStats[el.dataset.cs]; });
  $$('[data-csc]').forEach(el=>{ el.value=charStats[el.dataset.csc]||'#ffffff'; });
}
function wireCharStats(){
  $$('[data-csb]').forEach(el=>{ el.onchange=()=>{ if(charStats){ charStats[el.dataset.csb]=el.checked; saveCharStats(); } }; });
  $$('[data-cs]').forEach(el=>{ el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)&&charStats){ charStats[el.dataset.cs]=v; saveCharStats(); } }; });
  $$('[data-csc]').forEach(el=>{ el.onchange=()=>{ if(charStats){ charStats[el.dataset.csc]=el.value; saveCharStats(); } }; });
}

function renderHpBars(){
  if(!hpBars) return;
  $$('[data-hp]').forEach(el=>{ if(hpBars[el.dataset.hp]!==undefined) el.value=hpBars[el.dataset.hp]; });
  $$('[data-hpcolor]').forEach(el=>{ el.value=hpBars[el.dataset.hpcolor]||'#ffffff'; });
}
function wireHpBars(){
  $$('[data-hp]').forEach(el=>{ el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)&&hpBars){ hpBars[el.dataset.hp]=v; saveHpBars(); } }; });
  $$('[data-hpcolor]').forEach(el=>{ el.onchange=()=>{ if(hpBars){ hpBars[el.dataset.hpcolor]=el.value; saveHpBars(); } }; });
}

/* ── terrain color/transparency (POSTs the whole {terrain} object; rebuilds the terrain bitmap) ── */
const saveTerrain=()=>{ if(terrain) saveSetting('terrain',terrain); };
function renderTerrain(){
  if(!terrain) return;
  $$('[data-tcolor]').forEach(el=>{ el.value=terrain[el.dataset.tcolor]||'#ffffff'; });
  $$('[data-topacity]').forEach(el=>{ el.value=Math.round((terrain[el.dataset.topacity]??1)*100); });
  $$('[data-topv]').forEach(el=>{ el.textContent=Math.round((terrain[el.dataset.topv]??1)*100)+'%'; });
}
function wireTerrain(){
  $$('[data-tcolor]').forEach(el=>{ el.onchange=()=>{ if(terrain){ terrain[el.dataset.tcolor]=el.value; saveTerrain(); } }; });
  $$('[data-topacity]').forEach(el=>{
    const k=el.dataset.topacity, v=$(`[data-topv="${k}"]`);
    el.oninput=()=>{ if(v) v.textContent=el.value+'%'; };
    el.onchange=()=>{ if(terrain){ terrain[k]=(+el.value)/100; saveTerrain(); } };
  });
}

function iconRow(key,label,o){
  return `<div class="stylerow" data-k="${key}">
    <label class="sw"><input type="checkbox" class="i-en"${o.enabled?' checked':''}><span class="track"></span><span class="knob"></span></label>
    <span class="nm">${label}</span>
    ${pickerHtml(o.shape,o.color)}
    <input type="color" class="i-color" value="${o.color||'#ffffff'}">
    <input type="range" class="op i-op" min="0" max="100" value="${pct(o.opacity)}">
    <span class="opv">${pct(o.opacity)}%</span>
    <input type="number" class="numin sz i-size" step="0.1" min="0.5" value="${o.size}">
  </div>`;
}
function renderIcons(){
  if(!styles){ $('#iconStyles').innerHTML=''; return; }
  $('#iconStyles').innerHTML=ICON_KEYS.map(([k,l])=>iconRow(k,l,styles[k]||{})).join('');
  $$('#iconStyles .stylerow').forEach(row=>{
    const o=styles[row.dataset.k]; if(!o) return;
    const pk=row.querySelector('.iconpick');
    row.querySelector('.i-en').onchange=e=>{ o.enabled=e.target.checked; saveStyles(); };
    pk.onclick=()=>openIconPicker(pk,o.shape,n=>{ o.shape=n; refreshPicker(pk,n,o.color); saveStyles(); });
    row.querySelector('.i-color').onchange=e=>{ o.color=e.target.value; refreshPicker(pk,o.shape,o.color); saveStyles(); };
    const op=row.querySelector('.i-op'), opv=row.querySelector('.opv');
    op.oninput=()=>{ opv.textContent=op.value+'%'; };
    op.onchange=()=>{ o.opacity=(+op.value)/100; saveStyles(); };
    row.querySelector('.i-size').onchange=e=>{ const v=parseFloat(e.target.value); if(!isNaN(v)){ o.size=v; saveStyles(); } };
  });
}

/* Entity categories a mechanic rule can be gated to (value = Poe2Live.EntityCategory name). Empty
   selection = applies to every category. Labels are friendlier than the raw enum names. */
const MECH_CATS=[['Monster','Monsters'],['Chest','Chests'],['Other','Misc / POI'],
  ['Object','Terrain'],['Npc','NPCs'],['Transition','Transitions']];
function mechRow(m,i){
  const cats=m.categories||[];
  return `<div class="mechrow" data-i="${i}">
    <div class="top">
      <label class="sw"><input type="checkbox" class="m-en"${m.enabled?' checked':''}><span class="track"></span><span class="knob"></span></label>
      <input class="mname" placeholder="Name (e.g. Expedition)" value="${esc(m.name)}">
      <button class="delbtn m-del">Remove</button>
    </div>
    <input class="matchin m-match" placeholder="match terms, comma-separated (e.g. Strongbox, StrongBoxes)" value="${esc((m.match||[]).join(', '))}">
    <div class="mcats"><span class="mcats-lbl">Applies to</span>${MECH_CATS.map(([v,l])=>
      `<label class="catchip${cats.includes(v)?' on':''}"><input type="checkbox" class="m-cat" data-cat="${v}"${cats.includes(v)?' checked':''}>${l}</label>`).join('')}
      <span class="mcats-hint">${cats.length?'':'all types'}</span></div>
    <div class="ctl">
      ${pickerHtml(m.shape,m.color)}
      <input type="color" class="m-color" value="${m.color||'#ffffff'}">
      <input type="range" class="op m-op" min="0" max="100" value="${pct(m.opacity)}">
      <span class="opv">${pct(m.opacity)}%</span>
      <input type="number" class="numin sz m-size" step="0.1" min="0.5" value="${m.size}">
    </div>
  </div>`;
}
function renderMechanics(){
  if(!styles){ $('#mechList').innerHTML=''; return; }
  styles.mechanics=styles.mechanics||[];
  $('#mechList').innerHTML=styles.mechanics.map((m,i)=>mechRow(m,i)).join('');
  $$('#mechList .mechrow').forEach(row=>{
    const m=styles.mechanics[+row.dataset.i]; if(!m) return;
    const pk=row.querySelector('.iconpick');
    row.querySelector('.m-en').onchange=e=>{ m.enabled=e.target.checked; saveStyles(); };
    row.querySelector('.mname').onchange=e=>{ m.name=e.target.value; saveStyles(); };
    row.querySelector('.m-match').onchange=e=>{ m.match=e.target.value.split(',').map(s=>s.trim()).filter(Boolean); saveStyles(); };
    row.querySelectorAll('.m-cat').forEach(cb=>{ cb.onchange=()=>{
      m.categories=[...row.querySelectorAll('.m-cat:checked')].map(c=>c.dataset.cat);
      cb.closest('.catchip').classList.toggle('on',cb.checked);
      const h=row.querySelector('.mcats-hint'); if(h) h.textContent=m.categories.length?'':'all types';
      saveStyles(); }; });
    pk.onclick=()=>openIconPicker(pk,m.shape,n=>{ m.shape=n; refreshPicker(pk,n,m.color); saveStyles(); });
    row.querySelector('.m-color').onchange=e=>{ m.color=e.target.value; refreshPicker(pk,m.shape,m.color); saveStyles(); };
    const op=row.querySelector('.m-op'), opv=row.querySelector('.opv');
    op.oninput=()=>{ opv.textContent=op.value+'%'; };
    op.onchange=()=>{ m.opacity=(+op.value)/100; saveStyles(); };
    row.querySelector('.m-size').onchange=e=>{ const v=parseFloat(e.target.value); if(!isNaN(v)){ m.size=v; saveStyles(); } };
    row.querySelector('.m-del').onclick=()=>{ styles.mechanics.splice(+row.dataset.i,1); renderMechanics(); saveStyles(); };
  });
}
/* ── Rules tab: unified Display Rules + Hidden cull patterns ── */
let hidden=[], drules=[];
function flashF(){ const m=$('#savedMsgF'); if(!m) return; m.classList.add('show'); clearTimeout(m._t); m._t=setTimeout(()=>m.classList.remove('show'),1100); }
async function postHidden(body){ try{ await fetch('/api/hidden',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)}); flashF(); }catch(e){} }
async function loadFilters(){
  await loadModVocab();   // populate the mods autocomplete BEFORE rendering rule rows reference it
  await loadDrules();
  try{ const h=await getJSON('/api/hidden'); hidden=h.patterns||[]; }catch(e){ hidden=[]; }
  renderHidden();
}
/* The persistent monster-mod catalog feeds the <datalist> the Mods matcher autocompletes against, so
   you can pick a known aura/buff id instead of recalling it. Refreshed each time the Rules tab loads. */
let modLabelMap=new Map();
async function loadModVocab(){
  let entries=[];
  try{
    const r=await getJSON('/api/mods');
    entries=r.entries||((r.mods||[]).map(id=>({id,label:id})));
  }catch(_){}
  let dl=document.getElementById('modVocab');
  if(!dl){ dl=document.createElement('datalist'); dl.id='modVocab'; document.body.appendChild(dl); }
  dl.replaceChildren(...entries.map(m=>new Option(m.label,m.id)));
  modLabelMap=new Map(entries.map(m=>[m.id.toLowerCase(),m.label]));
}
function modLabel(term){ return modLabelMap.get(term.toLowerCase())||term; }
// Return null for a malformed saved expression. Its raw editor remains available and other edits
// leave the expression intact, preserving the matcher's fail-closed semantics.
function parseModGroups(mods){
  const clauses=(mods||[]).filter(s=>s!=='');
  if(clauses.some(s=>typeof s!=='string')) return null;
  const groups=clauses.map(s=>s.split('+').map(t=>t.trim()));
  return groups.some(g=>g.some(t=>!t))?null:groups;
}
function modRuleSummary(mods){
  const groups=parseModGroups(mods);
  return groups?groups.map(g=>g.map(modLabel).join(' AND ')).join(' OR '):(mods||[]).join(', ');
}
function modBuilderHtml(r){
  const groups=parseModGroups(r.mods);
  if(!groups) return '<div class="hint-row">Correct the raw mod expression to edit its groups.</div>';
  const active=Math.max(0,Math.min(r._modGroup??groups.length-1,groups.length-1));
  const chips=groups.map((g,gi)=>(gi?' <b>OR</b> ':'')+`<div class="modgroup${gi===active?' active':''}" data-group="${gi}" title="Select this alternative">${g.map((t,ti)=>`<span class="modterm" title="${esc(t)}">${esc(modLabel(t))}<button type="button" class="mod-remove" data-group="${gi}" data-term="${ti}" title="Remove ${esc(t)}">×</button></span>`).join(' <b>AND</b> ')}</div>`).join('');
  return `<div class="modgroups">${chips||'<span class="hint-row">Any monster mods</span>'}</div>
    <div class="modedit"><input class="matchin mod-pick" list="modVocab" placeholder="Search mod name, ID or enter a glob" autocomplete="off">
      <button type="button" class="chip mod-and">Add AND</button><button type="button" class="chip mod-or">Add OR</button></div>`;
}
function wireModBuilder(row,r,save){
  const picker=row.querySelector('.mod-pick');
  if(!picker) return;
  const commit=groups=>{ r.mods=groups.filter(g=>g.length).map(g=>g.join(' + ')); renderDrules(); save(); };
  const add=alternative=>{
    const term=picker.value.trim();
    if(!term||/[+,]/.test(term)) return;
    const groups=parseModGroups(r.mods)||[];
    const gi=alternative||!groups.length?groups.length:Math.max(0,Math.min(r._modGroup??groups.length-1,groups.length-1));
    if(gi===groups.length) groups.push([]);
    if(!groups[gi].some(t=>t.toLowerCase()===term.toLowerCase())) groups[gi].push(term);
    r._modGroup=gi; commit(groups);
  };
  row.querySelector('.mod-and').onclick=()=>add(false);
  row.querySelector('.mod-or').onclick=()=>add(true);
  picker.onkeydown=e=>{ if(e.key==='Enter'){e.preventDefault();add(false);} };
  row.querySelectorAll('.modgroup').forEach(g=>g.onclick=()=>{r._modGroup=+g.dataset.group;renderDrules();});
  row.querySelectorAll('.mod-remove').forEach(b=>b.onclick=e=>{
    e.stopPropagation(); const groups=parseModGroups(r.mods); if(!groups) return;
    const gi=+b.dataset.group; groups[gi].splice(+b.dataset.term,1);
    if(!groups[gi].length) groups.splice(gi,1);
    r._modGroup=Math.max(0,Math.min(gi,groups.length-1)); commit(groups);
  });
}

/* ── Display Rules: the unified ordered ruleset. The page holds the array, edits it, and re-POSTs
   the WHOLE list on any change (add / remove / reorder / toggle / field) — same pattern styles used. ── */
const DR_CATS=['Monster','Chest','Npc','Object','Other','Transition','Player','Tile'];
const DR_SELECTS=[['rarity','Rarity',['Normal','Magic','Rare','Unique']],['reaction','Reaction',['Hostile','Friendly']],
  ['life','Life',['Alive','Dead']],['chest','Chest',['Opened','Unopened']],['poi','POI',['Yes','No']],['encounter','Encounter',['Active','Complete']]];
let drSave=Promise.resolve();
async function saveDrules(){
  const body=JSON.stringify({rules:drules});
  drSave=drSave.catch(()=>{}).then(()=>fetch('/api/display-rules',{method:'POST',headers:{'Content-Type':'application/json'},body}));
  try{await drSave;flashF();}catch(e){}
}
async function loadDrules(){ try{ const r=await getJSON('/api/display-rules'); drules=r.rules||[]; }catch(e){ drules=[]; } renderDrules(); }
function drSel(f,l,o,cur){ return `<label class="drsel">${l}<select class="dr-cond" data-f="${f}"><option value=""${!cur?' selected':''}>any</option>`
  +o.map(x=>`<option${cur===x?' selected':''}>${x}</option>`).join('')+`</select></label>`; }
/* Concise matcher→action summary shown on the collapsed row so the list stays scannable. */
function drSummary(r){
  const p=[];
  p.push((r.categories&&r.categories.length)?r.categories.join('/'):'any type');
  if(r.match&&r.match.length) p.push('“'+r.match.join(', ')+'”');
  if(r.mods&&r.mods.length) p.push('mods: '+modRuleSummary(r.mods));
  ['rarity','reaction','life','chest','poi','encounter'].forEach(f=>{ if(r[f]) p.push(r[f]); });
  return esc(p.join(' · '));
}
function drRow(r,i){
  const open=!!r._open, cats=r.categories||[];
  const badges=(r.hide?'<span class="drbadge hide">hide</span>':'')
    +(r.navigable?'<span class="drbadge">path</span>':'');
  const body=open?`<div class="drbody">
      <div class="top"><input class="mname dr-name" value="${esc(r.name)}" placeholder="rule name"></div>
      <input class="matchin dr-match" placeholder="match: metadata terms, comma-separated (blank = any)" value="${esc((r.match||[]).join(', '))}">
      ${modBuilderHtml(r)}
      <input class="matchin dr-mods" aria-label="Raw monster mod expression" placeholder="Raw mods: Fire+Projectiles (AND), ManaSiphon (OR)" value="${esc((r.mods||[]).join(', '))}">
      <div class="mcats"><span class="mcats-lbl">Type</span>${DR_CATS.map(c=>
        `<label class="catchip${cats.includes(c)?' on':''}"><input type="checkbox" class="dr-cat" data-cat="${c}"${cats.includes(c)?' checked':''}>${c}</label>`).join('')}</div>
      <div class="drconds">${DR_SELECTS.map(([f,l,o])=>drSel(f,l,o,r[f])).join('')}</div>
      <div class="ctl">
        <label class="drflag dr-hideflag" title="hide matching entities entirely"><input type="checkbox" class="dr-hide"${r.hide?' checked':''}> Hide</label>
        ${pickerHtml(r.shape,r.color)}
        <input type="color" class="dr-color" value="${r.color||'#ffffff'}">
        <input type="range" class="op dr-op" min="0" max="100" value="${pct(r.opacity)}"><span class="opv">${pct(r.opacity)}%</span>
        <input type="number" class="numin sz dr-size" step="0.1" min="0.5" value="${r.size}">
        <input class="mname dr-label" style="flex:1;min-width:70px" value="${esc(r.label||'')}" placeholder="label (optional)">
        <label class="drflag" title="qualify as an auto-path navigation target"><input type="checkbox" class="dr-nav"${r.navigable?' checked':''}> Auto-path</label>
      </div>
    </div>`:'';
  return `<div class="mechrow drrow${r.hide?' hideon':''}${open?' open':''}${r.enabled?'':' off'}" data-i="${i}">
    <div class="drhead">
      <span class="drdrag" title="drag to reorder">⋮⋮</span>
      <span class="dridx" title="rule order (#1 = highest precedence)">#${i+1}</span>
      <label class="sw" title="enabled"><input type="checkbox" class="dr-en"${r.enabled?' checked':''}><span class="track"></span><span class="knob"></span></label>
      <span class="drcaret">${open?'▾':'▸'}</span>
      <span class="drswatch" style="color:${r.color||'#fff'}">${r.hide?'':iconSvg(r.shape,r.color)}</span>
      <span class="drnm">${esc(r.name||'(unnamed)')}</span>
      <span class="drsum">${drSummary(r)}</span>
      <span class="drbadges">${badges}</span>
      <span class="drord">
        <button class="ordbtn dr-top" title="bring to top (highest precedence)">⤒</button>
        <button class="ordbtn dr-up" title="higher precedence">▲</button>
        <button class="ordbtn dr-dn" title="lower precedence">▼</button>
        <button class="ordbtn dr-bot" title="bring to bottom (lowest precedence)">⤓</button>
        <button class="ordbtn dr-dup" title="duplicate rule below">⧉</button>
      </span>
      <button class="delbtn dr-del" title="remove">✕</button>
    </div>
    ${body}
  </div>`;
}
let _drDragIdx=-1;
function clearDrDropMarks(){ $$('#drList .drrow').forEach(x=>x.classList.remove('dragging','drop-above','drop-below')); }
function renderDrules(){
  const host=$('#drList'); if(!host) return;
  host.innerHTML = drules.length ? drules.map(drRow).join('') : '<div class="row"><div class="rl hint-row">No display rules yet. Add one below.</div></div>';
  $$('#drList .drrow').forEach(row=>{
    const i=+row.dataset.i, r=drules[i]; if(!r) return;
    const save=saveDrules;
    // Header (always present): click anywhere except a control toggles expand.
    row.querySelector('.drhead').onclick=e=>{ if(e.target.closest('input,button,select,label,.drord,.drdrag')) return; r._open=!r._open; renderDrules(); };
    row.querySelector('.dr-en').onchange=e=>{ r.enabled=e.target.checked; row.classList.toggle('off',!r.enabled); save(); };
    row.querySelector('.dr-top').onclick=()=>{ if(i>0){ const [moved]=drules.splice(i,1); drules.unshift(moved); renderDrules(); save(); } };
    row.querySelector('.dr-up').onclick=()=>{ if(i>0){ const t=drules[i-1]; drules[i-1]=drules[i]; drules[i]=t; renderDrules(); save(); } };
    row.querySelector('.dr-dn').onclick=()=>{ if(i<drules.length-1){ const t=drules[i+1]; drules[i+1]=drules[i]; drules[i]=t; renderDrules(); save(); } };
    row.querySelector('.dr-bot').onclick=()=>{ if(i<drules.length-1){ const [moved]=drules.splice(i,1); drules.push(moved); renderDrules(); save(); } };
    row.querySelector('.dr-dup').onclick=()=>{
      const copy=JSON.parse(JSON.stringify(r));
      delete copy._modGroup;
      copy.name=(copy.name||'Rule')+' (copy)';
      copy._open=true;
      drules.splice(i+1,0,copy);
      renderDrules(); save();
      const dupEl=host.querySelector(`.drrow[data-i="${i+1}"]`);
      if(dupEl) dupEl.scrollIntoView({block:'nearest'});
    };
    row.querySelector('.dr-del').onclick=()=>{ drules.splice(i,1); renderDrules(); save(); };
    // Drag-and-drop reorder via the ⋮⋮ handle (doesn't interfere with text selection in inputs).
    const handle=row.querySelector('.drdrag');
    if(handle){
      handle.onmousedown=()=>{ row.draggable=true; };
      handle.onmouseup=()=>{ row.draggable=false; };
    }
    row.ondragstart=e=>{
      if(!row.draggable){ e.preventDefault(); return; }
      _drDragIdx=i;
      row.classList.add('dragging');
      e.dataTransfer.effectAllowed='move';
      try{ e.dataTransfer.setData('text/plain', String(i)); }catch(_){}
    };
    row.ondragend=()=>{ row.draggable=false; _drDragIdx=-1; clearDrDropMarks(); };
    row.ondragover=e=>{
      if(_drDragIdx<0 || _drDragIdx===i) return;
      e.preventDefault();
      e.dataTransfer.dropEffect='move';
      const rect=row.getBoundingClientRect();
      const above=(e.clientY - rect.top) < rect.height * 0.5;
      clearDrDropMarks();
      host.querySelector(`.drrow[data-i="${_drDragIdx}"]`)?.classList.add('dragging');
      row.classList.add(above?'drop-above':'drop-below');
    };
    row.ondrop=e=>{
      e.preventDefault();
      if(_drDragIdx<0 || _drDragIdx===i){ clearDrDropMarks(); return; }
      const rect=row.getBoundingClientRect();
      const above=(e.clientY - rect.top) < rect.height * 0.5;
      let target=above ? i : i+1;
      const from=_drDragIdx;
      _drDragIdx=-1;
      clearDrDropMarks();
      if(from<target) target--;
      if(from===target) return;
      const [moved]=drules.splice(from,1);
      drules.splice(target,0,moved);
      renderDrules(); save();
    };
    if(!r._open) return; // body controls only exist when expanded
    const pk=row.querySelector('.iconpick');
    row.querySelector('.dr-name').onchange=e=>{ r.name=e.target.value; save(); };
    row.querySelector('.dr-match').onchange=e=>{ r.match=e.target.value.split(',').map(s=>s.trim()).filter(Boolean); save(); };
    row.querySelector('.dr-mods').onchange=e=>{ r.mods=e.target.value.split(',').map(s=>s.trim()).filter(Boolean); delete r._modGroup; renderDrules(); save(); };
    wireModBuilder(row,r,save);
    row.querySelectorAll('.dr-cat').forEach(cb=>cb.onchange=()=>{ r.categories=[...row.querySelectorAll('.dr-cat:checked')].map(c=>c.dataset.cat); cb.closest('.catchip').classList.toggle('on',cb.checked); save(); });
    row.querySelectorAll('.dr-cond').forEach(sel=>sel.onchange=()=>{ r[sel.dataset.f]=sel.value||null; save(); });
    row.querySelector('.dr-hide').onchange=e=>{ r.hide=e.target.checked; row.classList.toggle('hideon',r.hide); save(); };
    pk.onclick=()=>openIconPicker(pk,r.shape,n=>{ r.shape=n; refreshPicker(pk,n,r.color); save(); });
    row.querySelector('.dr-color').onchange=e=>{ r.color=e.target.value; refreshPicker(pk,r.shape,r.color); save(); };
    const op=row.querySelector('.dr-op'),opv=row.querySelector('.opv'); op.oninput=()=>opv.textContent=op.value+'%'; op.onchange=()=>{ r.opacity=(+op.value)/100; save(); };
    row.querySelector('.dr-size').onchange=e=>{ const v=parseFloat(e.target.value); if(!isNaN(v)){ r.size=v; save(); } };
    row.querySelector('.dr-label').onchange=e=>{ r.label=e.target.value; save(); };
    row.querySelector('.dr-nav').onchange=e=>{ r.navigable=e.target.checked; save(); };
  });
  applyDrSearch();
}
$('#drAdd')?.addEventListener('click',()=>{ if($('#drSearch')?.value) $('#drSearch').value=''; drules.push({enabled:true,name:'New rule',categories:[],match:[],shape:'Circle',color:'#ffd926',opacity:1,size:4,_open:true}); renderDrules(); saveDrules(); });

/* ── Add-rule picker: browse the area's live ENTITIES + terrain TILE names + monster MODS, filter,
   click to seed a rule (entity → entity rule by category; tile → Tile rule; mod → Monster rule whose
   Mods matcher targets that affix id). Removes the guesswork of typing metadata/mod ids. ── */
let _pickEl=null, _pickEnts=[], _pickTiles=[], _pickKind='all', _pickQ='';
const lastSeg=s=>((s||'').split('/').pop()||'').replace(/@\d+$/,'').replace(/\.tdt$/i,'');
function ensurePick(){
  if(_pickEl) return _pickEl;
  _pickEl=document.createElement('div'); _pickEl.id='pickPop';
  _pickEl.innerHTML=`<div class="pickbox">
    <div class="pickhead">
      <input id="pickSearch" type="search" placeholder="filter by name / metadata / tile path / mod id…">
      <span class="pickkinds"><button class="chip on" data-k="all">All</button><button class="chip" data-k="entity">Entities</button><button class="chip" data-k="tile">Tiles</button><button class="chip" data-k="mod">Mods</button></span>
      <button class="pickclose" title="close">✕</button>
    </div>
    <div class="picklist" id="pickList"></div>
    <div class="pickfoot">Click a target to add a rule for it (opens expanded to refine). Entities seed an entity rule; tiles seed a Tile rule; mods seed a Monster rule matching that affix.</div>
  </div>`;
  document.body.appendChild(_pickEl);
  _pickEl.querySelector('.pickclose').onclick=()=>_pickEl.classList.remove('open');
  _pickEl.onclick=e=>{ if(e.target===_pickEl) _pickEl.classList.remove('open'); };
  _pickEl.querySelector('#pickSearch').oninput=e=>{ _pickQ=e.target.value.toLowerCase(); renderPick(); };
  _pickEl.querySelectorAll('.pickkinds .chip').forEach(c=>c.onclick=()=>{ _pickKind=c.dataset.k; _pickEl.querySelectorAll('.pickkinds .chip').forEach(x=>x.classList.toggle('on',x===c)); renderPick(); });
  return _pickEl;
}
async function openPicker(){
  const pop=ensurePick(); pop.classList.add('open');
  _pickQ=''; _pickKind='all';
  pop.querySelector('#pickSearch').value=''; pop.querySelectorAll('.pickkinds .chip').forEach((x,j)=>x.classList.toggle('on',j===0));
  $('#pickList').innerHTML='<div class="pickempty">Loading…</div>';
  try{ _pickEnts=await getJSON('/entities?limit=1000')||[]; }catch(_){ _pickEnts=[]; }
  try{ const t=await getJSON('/api/tiles'); _pickTiles=(t&&t.tiles)||[]; }catch(_){ _pickTiles=[]; }
  renderPick(); pop.querySelector('#pickSearch').focus();
}
/* Aggregate the live entities' affix-mod ids into distinct rows: one per mod id, with a carrier
   count and a few example monster names — so you can see which auras/buffs are actually in the zone
   right now and pick one to track. (Each entity lists a mod id at most once, so count = #monsters.) */
function pickMods(){
  const map=new Map(); // modId -> {count, names:Set}
  _pickEnts.forEach(e=>{ (e.mods||[]).forEach(m=>{ if(!m)return; let v=map.get(m); if(!v){v={count:0,names:new Set()}; map.set(m,v);} v.count++; const nm=e.name||lastSeg(e.metadata); if(nm) v.names.add(nm); }); });
  return [...map.entries()].sort((a,b)=>b[1].count-a[1].count).map(([m,v])=>({
    kind:'mod', cat:'Mod', name:m, modId:m, count:v.count,
    sub:[...v.names].slice(0,4).join(', ')||'monster affix',
  }));
}
function pickItems(){
  const q=_pickQ, out=[];
  if(_pickKind==='all'||_pickKind==='entity'){
    const seen=new Set();
    _pickEnts.forEach(e=>{ const k=e.category+'|'+e.metadata; if(seen.has(k))return; seen.add(k);
      if(q && !((e.metadata||'').toLowerCase().includes(q)||(e.name||'').toLowerCase().includes(q)||(e.category||'').toLowerCase().includes(q)))return;
      out.push({kind:'entity',cat:e.category,name:e.name||lastSeg(e.metadata),sub:e.metadata,rarity:e.rarity}); });
  }
  if(_pickKind==='all'||_pickKind==='tile'){
    _pickTiles.forEach(p=>{ if(q && !p.toLowerCase().includes(q))return; out.push({kind:'tile',cat:'Tile',name:lastSeg(p),sub:p}); });
  }
  if(_pickKind==='all'||_pickKind==='mod'){
    pickMods().forEach(it=>{ if(q && !(it.name.toLowerCase().includes(q)||it.sub.toLowerCase().includes(q)))return; out.push(it); });
  }
  return out;
}
function renderPick(){
  const items=pickItems(), list=$('#pickList');
  list.innerHTML = items.length ? items.slice(0,600).map((it,i)=>
    `<div class="pickrow" data-i="${i}"><span class="pickbadge ${it.kind}">${it.kind==='tile'?'TILE':it.kind==='mod'?'MOD':esc(it.cat)}</span>`
    +`<span class="picknm">${esc(it.name)}</span><span class="picksub">${esc(it.sub)}</span>`
    +(it.kind==='mod'?`<span class="pickcount">×${it.count}</span>`:'')
    +(it.rarity&&it.rarity!=='NonMonster'?`<span class="pickrar">${esc(it.rarity)}</span>`:'')+`</div>`).join('')
    : `<div class="pickempty">No matches${(_pickEnts.length+_pickTiles.length===0)?' — are you in game?':''}.</div>`;
  $$('#pickList .pickrow').forEach(row=>row.onclick=()=>pickItem(items[+row.dataset.i]));
}
function pickItem(it){
  if(!it) return;
  const fullMeta=(it.sub||'').replace(/@\d+$/,'');
  let r;
  if(it.kind==='tile')
    r={enabled:true,name:it.name,categories:['Tile'],match:fullMeta?[fullMeta]:[],shape:'Diamond',color:'#f259f2',opacity:1,size:5,navigable:true,_open:true};
  else if(it.kind==='mod')
    r={enabled:true,name:it.name,categories:['Monster'],match:[],mods:[it.modId],shape:'Star',color:'#26d9c0',opacity:1,size:6,_open:true};
  else
    r={enabled:true,name:it.name,categories:[it.cat],match:fullMeta?[fullMeta]:[],shape:'Star',color:'#ffd926',opacity:1,size:6,_open:true};
  if($('#drSearch')?.value) $('#drSearch').value='';
  drules.unshift(r); renderDrules(); saveDrules();
  _pickEl.classList.remove('open');
  const first=$('#drList .drrow'); if(first) first.scrollIntoView({block:'center'});
}
$('#drPick')?.addEventListener('click',openPicker);
function renderHidden(){
  $('#hideList').innerHTML = hidden.length ? hidden.map(p=>
    `<span class="chip on" data-p="${esc(p)}">${esc(p)} <b style="margin-left:5px;cursor:pointer">&#10005;</b></span>`).join('')
    : '<span style="color:var(--ink-faint);font-size:11px;font-style:italic">Nothing hidden.</span>';
  $$('#hideList .chip').forEach(c=>c.querySelector('b').onclick=()=>{ postHidden({remove:c.dataset.p}).then(loadFilters); });
}
$('#hideAdd').onclick=()=>{
  const p=$('#hidePattern').value.trim(); if(!p) return;
  $('#hidePattern').value='';
  postHidden({add:p}).then(loadFilters);
};
$('#hidePattern').onkeydown=e=>{ if(e.key==='Enter') $('#hideAdd').click(); };

/* ── Landmarks tab: view/edit the curated map-label table (baked + user overlay) + import/export ── */
let lmEntries=[], lmAreaOnly=true, lmQ='';
function flashL(){ const m=$('#savedMsgL'); if(!m) return; m.classList.add('show'); clearTimeout(m._t); m._t=setTimeout(()=>m.classList.remove('show'),1100); }
async function loadLandmarks(){
  try{ const r=await getJSON('/api/landmarks'); lmEntries=r.entries||[]; }catch(e){ lmEntries=[]; }
  const a=$('#lmArea'); if(a && !a.value) a.value=(state&&state.areaCode)||'';
  renderLandmarks();
}
async function postLandmarks(body){
  try{ const r=await fetch('/api/landmarks',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)}); const j=await r.json(); if(j&&j.entries) lmEntries=j.entries; flashL(); }catch(e){}
  renderLandmarks();
}
function lmRow(e){
  const badge=e.suppressed?'hidden':e.source;
  const del=e.suppressed?'Restore':(e.source==='user'?'Remove':'Hide');
  return `<div class="lmrow${e.suppressed?' sup':''}" data-area="${esc(e.area)}" data-pat="${esc(e.pattern)}">
    <span class="lmbadge ${badge}">${badge}</span>
    <span class="lmarea">${esc(e.area)}</span>
    <input class="mname lmlabel" value="${esc(e.label||'')}" placeholder="${e.suppressed?'(hidden)':'label'}">
    <span class="lmpath" title="${esc(e.pattern)}">${esc(e.pattern)}</span>
    <button class="delbtn lm-del">${del}</button>
  </div>`;
}
function renderLandmarks(){
  const host=$('#lmList'); if(!host) return;
  const area=(state&&state.areaCode)||'';
  const rows=lmEntries.filter(e=>{
    if(lmAreaOnly && e.area!=='*' && e.area!==area) return false;
    if(lmQ){ if(!((e.area+' '+e.pattern+' '+(e.label||'')).toLowerCase().includes(lmQ))) return false; }
    return true;
  });
  host.innerHTML = rows.length ? rows.map(lmRow).join('')
    : `<div class="row"><div class="rl hint-row">No curated landmarks${lmAreaOnly?' for this area ('+esc(area||'—')+')':''}. Add one below${lmAreaOnly?', or turn off &ldquo;This area only&rdquo;':''}.</div></div>`;
  $$('#lmList .lmrow').forEach(row=>{
    const area=row.dataset.area, pat=row.dataset.pat, e=lmEntries.find(x=>x.area===area&&x.pattern===pat); if(!e) return;
    row.querySelector('.lmlabel').onchange=ev=>postLandmarks({set:{area,pattern:pat,label:ev.target.value}});
    row.querySelector('.lm-del').onclick=()=>{
      if(e.suppressed || e.source==='user') postLandmarks({remove:{area,pattern:pat}}); // restore baked / delete user
      else postLandmarks({set:{area,pattern:pat,label:null}});                          // suppress a baked entry
    };
  });
}
$('#lmSearch')?.addEventListener('input',e=>{ lmQ=e.target.value.toLowerCase(); renderLandmarks(); });
$('#lmAreaOnly')?.addEventListener('click',()=>{ lmAreaOnly=!lmAreaOnly; $('#lmAreaOnly').classList.toggle('on',lmAreaOnly); renderLandmarks(); });
$('#lmAdd')?.addEventListener('click',()=>{
  const area=($('#lmArea').value||'').trim(), pat=($('#lmPat').value||'').trim(), label=($('#lmLabel').value||'').trim();
  if(!area||!pat||!label) return;
  $('#lmPat').value=''; $('#lmLabel').value='';
  postLandmarks({set:{area,pattern:pat,label}});
});
$('#lmExport')?.addEventListener('click',async()=>{
  try{ const txt=await (await fetch('/api/landmarks?export=1',{cache:'no-store'})).text();
    const a=document.createElement('a'); a.href=URL.createObjectURL(new Blob([txt],{type:'application/json'}));
    a.download='CustomLandmarks.json'; a.click(); URL.revokeObjectURL(a.href);
  }catch(e){}
});
$('#lmImport')?.addEventListener('click',()=>{
  const inp=document.createElement('input'); inp.type='file'; inp.accept='.json,application/json';
  inp.onchange=()=>{ const f=inp.files&&inp.files[0]; if(!f) return; const rd=new FileReader();
    rd.onload=()=>{ try{ postLandmarks({import:JSON.parse(rd.result)}); }catch(_){ alert('Invalid JSON file'); } };
    rd.readAsText(f); };
  inp.click();
});

/* ── atlas tab (read-only inspection of the map-data we can read) ── */
let atlasOptsWired=false, atlasGroupsData=[];
async function wireAtlasOpts(){
  let s; try{ s=await getJSON('/api/settings'); }catch(e){ return; }
  document.querySelectorAll('#atlasOpts [data-atset]').forEach(el=>{
    const k=el.dataset.atset;
    if(el.type==='checkbox'){ el.checked=!!s[k]; el.onchange=()=>saveSetting(k,el.checked); }
    else { el.value=s[k]; el.onchange=()=>saveSetting(k, parseFloat(el.value)); }
  });
  atlasGroupsData = Array.isArray(s.atlasGroups) ? s.atlasGroups.map(g=>({name:g.name||'',color:g.color||'#E0B341',maps:(g.maps||[]).slice()})) : [];
  renderAtlasGroups();
}
function saveAtlasGroups(){ saveSetting('atlasGroups', atlasGroupsData); }
function renderAtlasGroups(){
  const box=document.querySelector('#atlasGroups'); if(!box) return;
  if(atlasGroupsData.length===0){ box.innerHTML='<span class="hint-row" style="opacity:.6">No groups. Maps in a group draw in its colour when tracked.</span>'; return; }
  box.innerHTML = atlasGroupsData.map((g,i)=>
    '<div style="display:grid;grid-template-columns:130px 44px 1fr 60px;gap:8px;align-items:start;padding:5px 0;border-bottom:1px solid var(--line)">'
    +'<input data-gi="'+i+'" data-gf="name" value="'+esc(g.name)+'" placeholder="group name" style="width:100%">'
    +'<input data-gi="'+i+'" data-gf="color" type="color" value="'+esc(g.color)+'" style="width:40px;height:28px;padding:0;border:none;background:none">'
    +'<textarea data-gi="'+i+'" data-gf="maps" rows="2" placeholder="one map name per line" style="width:100%;resize:vertical">'+esc((g.maps||[]).join('\n'))+'</textarea>'
    +'<button class="chip" data-gdel="'+i+'">Delete</button></div>'
  ).join('');
  box.querySelectorAll('[data-gf]').forEach(el=>{
    const i=+el.dataset.gi, f=el.dataset.gf;
    el.onchange=()=>{ if(f==='maps') atlasGroupsData[i].maps=el.value.split('\n').map(x=>x.trim()).filter(Boolean); else atlasGroupsData[i][f]=el.value; saveAtlasGroups(); };
  });
  box.querySelectorAll('[data-gdel]').forEach(b=>b.onclick=()=>{ atlasGroupsData.splice(+b.dataset.gdel,1); renderAtlasGroups(); saveAtlasGroups(); });
}
document.querySelector('#atlasGroupAdd')?.addEventListener('click',()=>{ atlasGroupsData.push({name:'New group',color:'#E0B341',maps:[]}); renderAtlasGroups(); saveAtlasGroups(); });
async function loadAtlas(){
  $('#atlasStatus').textContent='reading…';
  if(!atlasOptsWired){ atlasOptsWired=true; wireAtlasOpts(); }
  try{ atlasData=await getJSON('/api/atlas'); }catch(e){ atlasData={located:false,note:'request failed'}; }
  renderAtlas();
}
function renderAtlas(){
  const d=atlasData; if(!d){ return; }
  const st=$('#atlasStatus'); const nd=d.nodes;
  if(!(nd&&nd.total)) st.textContent = d.note || 'atlas closed — open it in-game + Refresh';
  else st.textContent = nd.total+' nodes · '+nd.hasContent+' with content · '
        +(d.allKinds?.length||0)+' kind / '+(d.allTags?.length||0)+' content / '+(d.allMaps?.length||0)+' map filters';
  // Seed active rules from the overlay (once): tracked + arrow sets. Then render the filter table.
  if(atlasHl===null){ atlasHl=new Set((d.highlightTags||[]).map(t=>t.toLowerCase())); atlasNav=new Set((d.navTags||[]).map(t=>t.toLowerCase())); atlasArrow=new Set((d.arrowTags||[]).map(t=>t.toLowerCase())); }
  renderAtlasHighlight(d);
}
// Biome index → friendly-ish label (best-effort; index is the ground truth).
const BIOMES=['Grass','Sand','Swamp','Forest','Snow','Stone','Volcanic','Coast','Cave','Vaal','Water','Desert','Special'];
const biomeName=i=>(i>=0&&i<BIOMES.length)?BIOMES[i]:('biome '+i);

// Highlight-rule chips: one per distinct content tag on the atlas. Click to toggle → ONLY matching maps
// are drawn in-game. Active set is pushed to the overlay (persisted there).
// Classify a filter row into a category for the table (and grouping/colour).
function catContent(t){ const s=t.toLowerCase(); if(/not shown|\[dnt\]/.test(s))return'Hidden'; if(/boss/.test(s))return'Boss'; if(/influence/.test(s))return'Influence'; return'Mechanic'; }
function catMap(t){ const s=t.toLowerCase(); if(/citadel/.test(s))return'Citadel'; if(/tower/.test(s))return'Tower'; if(/temple/.test(s))return'Temple'; if(/vaal/.test(s))return'Vaal'; return'Map'; }
// Per-category colour (badge tint).
const CATCOL={Boss:'#e0533a',Mechanic:'#3ca0ff',Influence:'#a06cff',Hidden:'#ff5db1',Citadel:'#e0b341',Castle:'#ef8752','Usable Outpost':'#3dd68c','Player Hideout':'#ffd24d',Tower:'#2fb6a8',Temple:'#d98a2b',Vaal:'#c0395a',Unique:'#c678dd',Merchant:'#5aa9e6',Map:'#8a93a0',Type:'#d98a2b'};
function catBadge(cat){ const c=CATCOL[cat]||'#8a93a0'; return '<span style="display:inline-block;padding:1px 8px;border-radius:10px;font-size:11px;font-weight:600;background:'+c+'26;color:'+c+';border:1px solid '+c+'66">'+esc(cat)+'</span>'; }
// Build the unified filter list (content + map) with {title,count,cat,group}.
function atlasFilterRows(d){
  const rows=[];
  // Kind rows first: tracking one (e.g. "Tower") rings + routes to EVERY map of that archetype.
  (d.allKinds||[]).forEach(t=>rows.push({title:t.tag,count:t.count,group:'Kind',cat:t.tag}));
  // Type rows (#7): maps.json type/tags — unique / lineage / arbiter. One-click route-to-all-of-a-kind.
  (d.allDataTags||[]).forEach(t=>rows.push({title:t.tag,count:t.count,group:'Type',cat:'Type'}));
  (d.allTags||[]).forEach(t=>rows.push({title:t.tag,count:t.count,group:'Content',cat:catContent(t.tag),desc:t.desc}));
  (d.allMaps||[]).forEach(t=>rows.push({title:t.tag,count:t.count,group:'Map',cat:catMap(t.tag)}));
  return rows;
}
let atlasHlSort={key:'count',dir:-1};
function renderAtlasHighlight(d){
  const box=$('#atlasHlTable'); if(!box) return;
  let rows=atlasFilterRows(d);
  if(rows.length===0){ box.innerHTML='<span class="hint-row" style="padding:8px;display:block">No filters yet (open the Atlas + Refresh).</span>'; updateHlCount(); return; }
  if(atlasGroup!=='all') rows=rows.filter(r=>r.group===atlasGroup);
  const flt=($('#atlasHlFilter')?.value||'').trim().toLowerCase();
  if(flt) rows=rows.filter(r=>r.title.toLowerCase().includes(flt)||r.cat.toLowerCase().includes(flt)||r.group.toLowerCase().includes(flt));
  if(atlasHlSelOnly) rows=rows.filter(r=>{const k=r.title.toLowerCase(); return atlasHl.has(k)||atlasNav.has(k)||atlasArrow.has(k);});
  const k=atlasHlSort.key, dir=atlasHlSort.dir;
  rows.sort((a,b)=>{
    const ak=a.title.toLowerCase(), bk=b.title.toLowerCase();
    let v;
    if(k==='count') v=a.count-b.count;
    else if(k==='trk') v=(atlasHl.has(ak)?1:0)-(atlasHl.has(bk)?1:0);
    else if(k==='nav') v=(atlasNav.has(ak)?1:0)-(atlasNav.has(bk)?1:0);
    else if(k==='arw') v=(atlasArrow.has(ak)?1:0)-(atlasArrow.has(bk)?1:0);
    else v=(''+a[k]).localeCompare(''+b[k]);
    return v*dir || a.title.localeCompare(b.title);
  });
  const sa=key=> atlasHlSort.key===key ? (atlasHlSort.dir<0?' ▼':' ▲') : '';
  const cell='display:grid;grid-template-columns:30px 30px 34px 1fr 50px 90px;gap:8px;align-items:center;padding:5px 9px';
  let html='<div style="'+cell+';position:sticky;top:0;background:var(--panel,#1a1a1a);border-bottom:1px solid var(--line);font-weight:600;font-size:11px;text-transform:uppercase;opacity:.75">'
    +'<span data-sort="trk" title="Highlight: ring the map in-game (click to sort)" style="cursor:pointer">&#9745;'+sa('trk')+'</span>'
    +'<span data-sort="nav" title="Nav-to: draw a route to it (click to sort)" style="cursor:pointer">&#8674;'+sa('nav')+'</span>'
    +'<span data-sort="arw" title="Arrow: edge arrow toward it when off-screen (click to sort)" style="cursor:pointer">&#10148;'+sa('arw')+'</span>'
    +'<span data-sort="title" style="cursor:pointer">Title'+sa('title')+'</span>'
    +'<span data-sort="count" style="cursor:pointer;text-align:right">Count'+sa('count')+'</span>'
    +'<span data-sort="cat" style="cursor:pointer">Category'+sa('cat')+'</span></div>';
  html+=rows.map(r=>{
    const key=r.title.toLowerCase(); const trk=atlasHl.has(key), nav=atlasNav.has(key), arw=atlasArrow.has(key);
    return '<div class="hlrow" data-tag="'+esc(r.title)+'" title="click row = toggle Highlight" style="'+cell+';cursor:pointer;border-bottom:1px solid var(--line)'+((trk||nav||arw)?';background:rgba(60,160,255,.14)':'')+'">'
      +'<span style="font-size:15px">'+(trk?'☑':'☐')+'</span>'
      +'<span class="hlnav" data-tag="'+esc(r.title)+'" title="toggle nav-to (route)" style="font-size:15px;cursor:pointer;color:'+(nav?'#3ddc97':'#4a525c')+'">&#8674;</span>'
      +'<span class="hlarw" data-tag="'+esc(r.title)+'" title="toggle off-screen arrow" style="font-size:15px;cursor:pointer;color:'+(arw?'#e0b341':'#4a525c')+'">➤</span>'
      +'<span title="'+esc(r.desc||r.title)+'">'+esc(r.title)+'</span>'
      +'<span class="amono" style="text-align:right">'+r.count+'</span>'
      +'<span>'+catBadge(r.cat)+'</span></div>';
  }).join('');
  box.innerHTML=html;
  $$('#atlasHlTable [data-sort]').forEach(h=>h.onclick=()=>{ const key=h.dataset.sort; if(atlasHlSort.key===key) atlasHlSort.dir*=-1; else atlasHlSort={key,dir:(key==='count'||key==='trk'||key==='nav'||key==='arw')?-1:1}; renderAtlasHighlight(d); });
  $$('#atlasHlTable .hlnav[data-tag]').forEach(a=>a.onclick=e=>{
    e.stopPropagation(); const key=a.dataset.tag.toLowerCase();
    if(atlasNav.has(key)) atlasNav.delete(key); else atlasNav.add(key);
    renderAtlasHighlight(d); postAtlasHighlight();
  });
  $$('#atlasHlTable .hlarw[data-tag]').forEach(a=>a.onclick=e=>{
    e.stopPropagation(); const key=a.dataset.tag.toLowerCase();
    if(atlasArrow.has(key)) atlasArrow.delete(key); else atlasArrow.add(key);
    renderAtlasHighlight(d); postAtlasHighlight();
  });
  $$('#atlasHlTable .hlrow[data-tag]').forEach(row=>row.onclick=()=>{
    const key=row.dataset.tag.toLowerCase();
    if(atlasHl.has(key)) atlasHl.delete(key); else atlasHl.add(key);
    renderAtlasHighlight(d); postAtlasHighlight();
  });
  updateHlCount();
}
// Active-rule chips: one removable chip per tag that has any toggle on, showing which (✓⇢➤). Click ✕ to drop it.
function updateHlCount(){
  const box=$('#atlasActive'); if(!box) return;
  const keys=new Set([...(atlasHl||[]),...(atlasNav||[]),...(atlasArrow||[])]);
  if(keys.size===0){ box.innerHTML='<span class="hint-row" style="opacity:.6">No active rules &mdash; click a row or a Quick set.</span>'; return; }
  // Recover original-case titles from the data.
  const titleOf={}; (atlasData?atlasFilterRows(atlasData):[]).forEach(r=>titleOf[r.title.toLowerCase()]=r.title);
  const chip=k=>{ const t=titleOf[k]||k; const marks=(atlasHl.has(k)?'<span title="Highlight">&#9745;</span>':'')+(atlasNav.has(k)?'<span style="color:#3ddc97" title="Nav">&#8674;</span>':'')+(atlasArrow.has(k)?'<span style="color:#e0b341" title="Arrow">&#10148;</span>':'');
    return '<span class="achip" data-k="'+esc(k)+'" style="display:inline-flex;align-items:center;gap:5px;padding:3px 7px;margin:0 5px 5px 0;border:1px solid var(--line);border-radius:12px;font-size:12px;background:rgba(60,160,255,.10)">'+marks+'<b>'+esc(t)+'</b><span class="achipx" data-k="'+esc(k)+'" style="cursor:pointer;opacity:.6;font-weight:700">&times;</span></span>'; };
  box.innerHTML=[...keys].sort().map(chip).join('');
  $$('#atlasActive .achipx').forEach(x=>x.onclick=()=>{ const k=x.dataset.k; atlasHl.delete(k); atlasNav.delete(k); atlasArrow.delete(k); renderAtlasHighlight(atlasData); postAtlasHighlight(); });
}
// Push the active rules (original-case) to the overlay.
async function postAtlasHighlight(){
  // Build {tag,color,track,nav,arrow} rules: colour = the row's category colour, so in-game rings match the table.
  const rows=atlasData?atlasFilterRows(atlasData):[];
  const rules=rows.filter(r=>{const k=r.title.toLowerCase(); return atlasHl.has(k)||atlasNav.has(k)||atlasArrow.has(k);})
    .map(r=>{const k=r.title.toLowerCase(); return {tag:r.title, color:(CATCOL[r.cat]||'#3ca0ff'), track:atlasHl.has(k), nav:atlasNav.has(k), arrow:atlasArrow.has(k)};});
  // Retain saved targets absent from this character's current atlas.
  const posted=new Set(rules.map(r=>r.tag.toLowerCase()));
  for(const k of new Set([...atlasHl,...atlasNav,...atlasArrow])){
    if(!posted.has(k)) rules.push({tag:k,track:atlasHl.has(k),nav:atlasNav.has(k),arrow:atlasArrow.has(k)});
  }
  try{ await fetch('/api/atlas-highlight',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({rules})}); }catch(e){}
}
$('#atlasHlClear')?.addEventListener('click',()=>{ atlasHl.clear(); atlasNav.clear(); atlasArrow.clear(); if(atlasData) renderAtlasHighlight(atlasData); postAtlasHighlight(); });
$('#atlasHlFilter')?.addEventListener('input',()=>{ if(atlasData) renderAtlasHighlight(atlasData); });
$('#atlasHlSelOnly')?.addEventListener('click',e=>{ atlasHlSelOnly=!atlasHlSelOnly; e.target.classList.toggle('on',atlasHlSelOnly); if(atlasData) renderAtlasHighlight(atlasData); });
$('#atlasHelp')?.addEventListener('click',()=>{ const b=$('#atlasHelpBox'); if(b) b.hidden=!b.hidden; });
// Group filter chips (All / Kind / Content / Map).
$$('[data-group]').forEach(b=>b.addEventListener('click',()=>{ atlasGroup=b.dataset.group; $$('[data-group]').forEach(x=>x.classList.toggle('on',x===b)); if(atlasData) renderAtlasHighlight(atlasData); }));
// Quick presets: select matching rows and flip the relevant toggles in one click.
const ATLAS_PRESETS={
  castles: {m:r=>r.group==='Kind'&&r.title==='Castle', trk:1,nav:1,arw:1},
  outposts:{m:r=>r.group==='Kind'&&r.title==='Usable Outpost', trk:1,nav:0,arw:0},
  citadels:{m:r=>r.cat==='Citadel'||/citadel/i.test(r.title), trk:1,nav:1,arw:1},
  deadly:  {m:r=>/deadly/i.test(r.title),                     trk:1,nav:1,arw:0},
  bosses:  {m:r=>/boss/i.test(r.title),                       trk:1,nav:0,arw:0},
  towers:  {m:r=>r.cat==='Tower'||/tower/i.test(r.title),     trk:1,nav:1,arw:0},
  uniques: {m:r=>r.cat==='Unique'||/unique/i.test(r.title),   trk:1,nav:1,arw:0},
};
$$('#atlasPresets [data-preset]').forEach(b=>b.addEventListener('click',()=>{
  const p=ATLAS_PRESETS[b.dataset.preset]; if(!p||!atlasData) return;
  atlasFilterRows(atlasData).filter(p.m).forEach(r=>{ const k=r.title.toLowerCase(); if(p.trk)atlasHl.add(k); if(p.nav)atlasNav.add(k); if(p.arw)atlasArrow.add(k); });
  renderAtlasHighlight(atlasData); postAtlasHighlight();
}));

// Live-nodes grid: each row is a real atlas node. Click a row to SELECT it → the overlay highlights
// it in-game (projection calibration loop). Selection is the set of element addresses.
function renderAtlasNodes(d, f){
  let list=d.nodeList||[];
  if(f) list=list.filter(n=> (''+n.id).includes(f) || biomeName(n.biome).toLowerCase().includes(f)
      || (n.map||'').toLowerCase().includes(f) || (n.hasContent&&'content'.includes(f))
      || (!n.visited&&'unvisited'.includes(f)) || ('biome '+n.biome).includes(f)
      || (n.tags||[]).some(t=>t.toLowerCase().includes(f)));   // match on map name + content names
  if(list.length===0){ $('#atlasList').innerHTML='<div class="hint-row">No live nodes (open the Atlas in-game, then Refresh).</div>'; return; }
  // Content nodes first (the interesting ones), then by tag count.
  list=list.slice().sort((a,b)=>((b.tags||[]).length)-((a.tags||[]).length));
  const head='<div class="arow ahead nrow"><span>Map</span><span>Content</span><span>Biome</span><span>Pos</span></div>';
  const body=list.slice(0,1200).map(n=>{
    const sel=atlasSel.has(n.el)?' sel':'';
    const hot=((n.map&&atlasHl.has(n.map.toLowerCase()))||(n.tags||[]).some(t=>atlasHl.has(t.toLowerCase())));
    const val=(n.tags&&n.tags.length)?' val':'';
    const content=(n.tags||[]).map(t=>'<span class="ntag tc">'+esc(t)+'</span>').join(' ')||'<span class="hint-row">—</span>';
    return '<div class="arow nrow'+val+sel+(hot?' sel':'')+'" data-el="'+esc(n.el)+'">'
      +'<span title="'+esc(n.map||'')+'">'+esc(n.map||'—')+(n.visited?' <span class="ntag tv">✓</span>':'')+'</span>'
      +'<span>'+content+'</span><span>'+esc(biomeName(n.biome))+'</span>'
      +'<span class="amono">('+n.x+','+n.y+')</span></div>';
  }).join('');
  $('#atlasList').innerHTML=head+body
    +'<div class="hint-row" style="margin-top:10px"><b>Click a node row to highlight it in-game</b> (drives the overlay’s atlas highlight — use it to confirm positions / calibrate). Click again to deselect. Showing '+Math.min(list.length,1200)+' of '+list.length+' nodes.</div>';
  $$('#atlasList .nrow[data-el]').forEach(row=>row.onclick=()=>{
    const el=row.dataset.el;
    if(atlasSel.has(el)) atlasSel.delete(el); else atlasSel.add(el);
    row.classList.toggle('sel',atlasSel.has(el));
    postAtlasSel();
  });
}
async function postAtlasSel(){ try{ await fetch('/api/atlas-select',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({els:[...atlasSel]})}); }catch(e){} }

$('#atlasRefresh')?.addEventListener('click',loadAtlas);
$('#atlasSearch')?.addEventListener('input',()=>{ if(atlasData) renderAtlas(); });
$$('#atlasViewCatalog,#atlasViewRegion,#atlasViewNodes').forEach(b=>b?.addEventListener('click',()=>{
  atlasView=b.dataset.view;
  $$('#atlasViewCatalog,#atlasViewRegion,#atlasViewNodes').forEach(x=>x.classList.toggle('on',x===b));
  renderAtlas();
}));

/* ── left rail ── */
function renderState(){
  const s=state; if(!s) return;
  const hp=Math.max(0,Math.min(100,s.hpPct||0)), mp=Math.max(0,Math.min(100,s.manaPct||0)), es=Math.max(0,Math.min(100,s.esPct||0));
  $('#hpBar').style.width=hp+'%'; $('#mpBar').style.width=mp+'%'; $('#esBar').style.width=es+'%';
  $('#hpNum').textContent=hp.toFixed(0)+'%'; $('#mpNum').textContent=mp.toFixed(0)+'%'; $('#esNum').textContent=es.toFixed(0)+'%';
  const areaName=(s.areaName&&s.areaName!==s.areaCode)?s.areaName:'';
  $('#kAreaName').textContent=areaName||s.areaCode||'—';
  $('#kArea').textContent=s.areaCode||'—';
  const act=s.areaAct||0;
  $('#kAlvl').textContent=(act?'Act '+act+' · ':'')+(s.areaLevel?('lvl '+s.areaLevel):'—');
  $('#kMap').textContent=s.mapVisible?'yes':'no';
  $('#kFlask').textContent=(s.autoFlask?'on':'off')+(s.flask?' · '+s.flask:'');
  const fs=$('#flaskState'); if(fs) fs.textContent=(s.autoFlask?'ON':'OFF')+(s.flask?' · '+s.flask:'');
  $('#cEnt').textContent=s.entityCount||0;
  $('#cPoi').textContent=s.poiCount||0;
  $('#cMon').textContent=(s.counts&&s.counts.Monster)||0;
  $('#cLm').textContent=s.landmarkCount||0;
  $('#areaChip').innerHTML = (areaName||s.areaCode||'—') + ' <b>·</b> ' + (s.inGame?'in game':'town/menu');

  // Runeshape monoliths (from /state): each monolith's value-tier header (best ex · anchor · N holes)
  // with its priced reward rows. Sorted server-side by value; hidden when the area has none.
  const mc=$('#monoCard'), ml=$('#monoList');
  const monos=(s.monoliths||[]).slice().sort((a,b)=>(b.bestEx||0)-(a.bestEx||0));
  if(monos.length){
    mc.hidden=false;
    ml.innerHTML = monos.map(m=>{
      const tier = (m.bestEx||0)>=30 ? '#66e066' : (m.bestEx||0)>=18 ? '#e6c84d' : '#cfcfcf';
      const hdr = (m.bestEx>0?('<b style="color:'+tier+'">'+Math.round(m.bestEx)+' ex</b> · '):'')
                + esc(m.anchor||'?') + ' · ' + (m.holes||0) + 'h' + (m.collected?' · <span style="opacity:.6">collected</span>':'');
      const rows=(m.rewards||[]).filter(r=>r.ex>0).slice(0,6)
        .map(r=>'<div style="display:flex;justify-content:space-between;gap:8px"><span>'+esc(r.name)+(r.count>1?(' ×'+r.count):'')+'</span><span style="opacity:.85">'+Math.round(r.ex)+' ex</span></div>').join('');
      return '<div style="margin:0 0 9px"><div style="margin-bottom:2px">'+hdr+'</div>'
           + '<div style="font-size:12px;opacity:.9;padding-left:8px">'+(rows||'<span style="opacity:.6">no priced rewards</span>')+'</div></div>';
    }).join('');
  } else { mc.hidden=true; ml.innerHTML=''; }

  // Zone leveling notes (from /api/zone): title + note text, hidden when there's nothing to show.
  const zn=$('#zoneNotes');
  if(zone && (zone.notes||'').trim()){
    zn.hidden=false;
    zn.innerHTML='<div class="zt">'+esc(zone.title||zone.name||'')+'</div>'+esc(zone.notes);
  } else { zn.hidden=true; }
}

// Update banner: show a download link if a newer version exists on GitHub (best-effort).
async function checkVersion(){
  try{
    const v=await getJSON('/api/version');
    if(v && v.updateAvailable){
      const b=$('#updateBanner'); if(!b) return;
      const m=$('#updateMsg'); if(m) m.textContent=' — '+(v.latest||'')+' (you have v'+(v.current||'?')+')';
      b.href=v.url||'#'; b.hidden=false; b.style.display='flex';
    }
  }catch(e){}
}

/* ── expedition planner tab ── */
let expData=null, expSettings=null, expWired=false;
async function pollExpedition(forceControls){
  try{
    expData = await getJSON('/api/expedition');
    if(!expSettings || forceControls){
      expSettings = JSON.parse(JSON.stringify(expData.settings || {}));
      renderExpeditionControls();
    }
    renderExpeditionLive();
  }catch(e){}
}
async function saveExpedition(payload){
  try{
    const r = await fetch('/api/expedition/settings',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(payload||expSettings)});
    const j = await r.json();
    if(j && j.settings){ expSettings = j.settings; }
    const el=$('#savedMsgExp'); if(el){ el.classList.add('show'); clearTimeout(el._t); el._t=setTimeout(()=>el.classList.remove('show'),1400); }
    pollExpedition(false);
  }catch(e){}
}
async function expAction(act){
  try{
    const r=await fetch('/api/expedition/action',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({action:act})});
    const j=await r.json();
    await pollExpedition(false);
    if(!j.ok && j.error) $('#expStatus').textContent=j.error;
  }catch(e){}
}
function renderExpeditionControls(){
  if(!expSettings || !expData) return;
  $$('[data-exp]').forEach(el=>{ el.checked = !!expSettings[el.dataset.exp]; });
  $$('[data-expc]').forEach(el=>{ if(expSettings[el.dataset.expc]) el.value = expSettings[el.dataset.expc]; });
  $$('[data-expn]').forEach(el=>{ const v=expSettings[el.dataset.expn]; if(v!==undefined) el.value = v; });
  $$('[data-exps]').forEach(el=>{ const v=expSettings[el.dataset.exps]; if(v!==undefined) el.value = v; });

  const present = new Set(expData.presentDangerKeys || []);
  const warns = new Set(expSettings.warnKeys || []);
  const dc = $('#expDangerChips');
  if(dc && expData.dangerCatalog){
    dc.innerHTML = expData.dangerCatalog.map(d=>{
      const on = warns.has(d.key);
      const here = present.has(d.key);
      const style = on ? 'border-color:#e05252;background:rgba(224,82,82,.22);color:#ffaaaa' : '';
      const dot = here ? '<span style="display:inline-block;width:7px;height:7px;border-radius:50%;background:#ff5555;margin-right:5px" title="Present in current area"></span>' : '';
      return '<button class="chip'+(on?' on':'')+'" data-warn="'+esc(d.key)+'" style="'+style+'">'+dot+esc(d.label)+'</button>';
    }).join('');
    $$('#expDangerChips [data-warn]').forEach(b=>b.onclick=()=>{
      const k=b.dataset.warn;
      const set=new Set(expSettings.warnKeys||[]);
      if(set.has(k)) set.delete(k); else set.add(k);
      expSettings.warnKeys=[...set];
      renderExpeditionControls();
      saveExpedition();
    });
  }

  const ut = $('#expUpsideTable');
  if(ut && expData.upsideCatalog){
    const rw = expSettings.remnantWeights || {};
    ut.innerHTML = expData.upsideCatalog.map(u=>{
      const cur = rw[u.key] || {multiplier:u.defMult, increase:u.defInc};
      return '<div style="display:flex;align-items:center;justify-content:space-between;gap:6px;padding:6px 8px;border:1px solid var(--border);border-radius:6px;font-size:12px">'
        +'<span>'+esc(u.label)+'</span>'
        +'<span style="display:flex;gap:4px;align-items:center">'
        +'<span style="opacity:.6">×</span><input class="numin" type="number" step="0.05" min="0" max="10" style="width:52px" data-rwk="'+esc(u.key)+'" data-rwf="multiplier" value="'+cur.multiplier+'">'
        +'<span style="opacity:.6">+</span><input class="numin" type="number" step="0.05" min="0" max="10" style="width:52px" data-rwk="'+esc(u.key)+'" data-rwf="increase" value="'+cur.increase+'">'
        +'</span></div>';
    }).join('');
    $$('#expUpsideTable [data-rwk]').forEach(inp=>inp.onchange=()=>{
      const k=inp.dataset.rwk, f=inp.dataset.rwf;
      expSettings.remnantWeights = expSettings.remnantWeights || {};
      expSettings.remnantWeights[k] = expSettings.remnantWeights[k] || {multiplier:1, increase:0};
      expSettings.remnantWeights[k][f] = parseFloat(inp.value)||0;
      saveExpedition();
    });
  }
  applyCardSearch('expedition');
}
function renderExpeditionLive(){
  const d = expData; if(!d) return;
  const st = $('#expStatus');
  if(!d.settings?.enabled) st.textContent = 'Planner disabled';
  else if(!d.hasEncounter) st.textContent = 'No expedition in area';
  else if(d.detonated) st.textContent = 'detonated';
  else st.textContent = (d.isLogbook ? 'Logbook · ' : 'Map · ') + d.searchState;

  const btnStart = $('#expStart'), btnStop = $('#expStop');
  if(btnStart){ btnStart.disabled = !!d.startBlockedReason; btnStart.title=d.startBlockedReason||''; }
  if(btnStop) btnStop.hidden = d.searchState !== 'searching';

  const present = new Set(d.presentDangerKeys || []);
  $$('#expDangerChips [data-warn]').forEach(b=>{
    const has = present.has(b.dataset.warn);
    b.style.boxShadow = has ? '0 0 0 1px rgba(255,100,100,.7)' : '';
  });

  const sum = $('#expSummary');
  if(sum){
    if(!d.hasEncounter){
      sum.innerHTML = '<span style="opacity:.65;font-size:12px">Enter a map or Logbook with an Expedition encounter to scan remnants and plan explosive placement.</span>';
    } else {
      const chip = (k,v,col)=>'<span class="chip" style="cursor:default'+(col?';color:'+col:'')+'">'+k+': <b>'+v+'</b></span>';
      sum.innerHTML =
        chip('Explosives', d.counterVerified ? d.remainingExplosives+'/'+d.totalExplosives : 'HUD count unavailable', '#ffd24d') +
        chip('Radius', Math.round(d.radiusGrid)+'g'+(d.radiusBonusPct?' (+'+d.radiusBonusPct+'%)':'')) +
        chip('Range', Math.round(d.rangeGrid)+'g'+(d.rangeBonusPct?' (+'+d.rangeBonusPct+'%)':'')) +
        chip('Remnants', d.remnantCount) +
        chip('Runic', d.runicCount, '#73a6ff') +
        chip('Chests', d.chestCount, '#e6c84d') +
        (d.monolithCount ? chip('Monoliths', d.monolithCount+' ('+Math.round(d.monolithTotalEx)+' ex)', '#66e066') : '') +
        (d.caveCount ? chip('Caves', d.caveCount, '#66e066') : '') +
        (d.bossCount ? chip('Boss', d.bossCount, '#ff7300') : '') +
        (d.warningCount ? chip('Avoid (Red X)', d.warningCount, '#ff6666') : '');
    }
  }

  const sw = $('#expStepsWrap'), tbl = $('#expStepsTbl'), hdr = $('#expScoreHdr');
  if(d.plan && d.plan.steps && d.plan.steps.length){
    sw.hidden = false;
    hdr.innerHTML = 'Best Score: <b style="color:#66e066">'+d.plan.totalScore.toFixed(2)+'</b>'
      + (d.plan.totalMonolithEx>0 ? ' · Captured Monoliths: <b style="color:#ffd24d">'+Math.round(d.plan.totalMonolithEx)+' ex</b>' : '')
      + ' · '+d.plan.iterations+' iters · '+(d.plan.elapsedMs/1000).toFixed(1)+'s'
      + (d.plan.warningsHit>0 ? ' · <b style="color:#ff6666">WARNING: '+d.plan.warningsHit+' avoided remnant(s) hit</b>' : ' · <span style="color:#66e066">0 warnings hit</span>');
    tbl.innerHTML = '<tr style="border-bottom:1px solid var(--border);opacity:.7;text-align:left"><th>#</th><th>Grid</th><th>+Score</th><th>Running</th><th>+Rem</th><th>+Loot</th><th>Warn</th><th>High-Value Capture</th></tr>'
      + d.plan.steps.map(s=>'<tr style="border-bottom:1px solid rgba(255,255,255,.05)">'
        +'<td style="padding:3px 6px;color:#ffd24d">#'+s.index+'</td>'
        +'<td style="padding:3px 6px">('+s.x+','+s.y+')</td>'
        +'<td style="padding:3px 6px;color:#66e066">+'+s.scoreDiff.toFixed(2)+'</td>'
        +'<td style="padding:3px 6px">'+s.runningScore.toFixed(2)+'</td>'
        +'<td style="padding:3px 6px">'+(s.newRemnants||'-')+'</td>'
        +'<td style="padding:3px 6px">'+(s.newLoot||'-')+'</td>'
        +'<td style="padding:3px 6px;color:'+(s.warnings?'#ff5555':'inherit')+'">'+(s.warnings||'-')+'</td>'
        +'<td style="padding:3px 6px;color:#ffd24d">'+esc(s.note||'')+'</td></tr>').join('');
  } else { sw.hidden = true; }

  const rw = $('#expRemnantsWrap'), rl = $('#expRemnantsList');
  if(d.remnants && d.remnants.length){
    rw.hidden = false;
    rl.innerHTML = d.remnants.map(r=>{
      const bad = !!r.warning;
      const bdr = bad ? 'border-color:#e05252;background:rgba(224,82,82,.10)' : '';
      return '<div style="padding:6px 8px;border:1px solid var(--border);border-radius:6px;'+bdr+'">'
        +'<div style="display:flex;justify-content:space-between;margin-bottom:2px"><span style="opacity:.7">('+r.x+','+r.y+')</span>'
        +(bad ? '<b style="color:#ff6666">X '+esc(r.warning)+'</b>' : '<span style="color:#66e066">Safe</span>')+'</div>'
        +'<div style="opacity:.85;line-height:1.35">'+r.mods.map(m=>'<span style="color:'+(m.startsWith('-')?'#f28b82':'#81c995')+'">'+esc(m)+'</span>').join(' · ')+'</div></div>';
    }).join('');
  } else { rw.hidden = true; }
  applyCardSearch('expedition');
}
function wireExpedition(){
  if(expWired) return; expWired=true;
  $('#expStart')?.addEventListener('click',()=>expAction('start'));
  $('#expStop')?.addEventListener('click',()=>expAction('stop'));
  $('#expClear')?.addEventListener('click',()=>expAction('clear'));
  $('#expReset')?.addEventListener('click',()=>saveExpedition({resetDefaults:true}).then(()=>pollExpedition(true)));
  $$('[data-exp]').forEach(el=>el.addEventListener('change',()=>{ if(!expSettings)return; expSettings[el.dataset.exp]=el.checked; saveExpedition(); }));
  $$('[data-expc]').forEach(el=>el.addEventListener('change',()=>{ if(!expSettings)return; expSettings[el.dataset.expc]=el.value; saveExpedition(); }));
  $$('[data-expn]').forEach(el=>el.addEventListener('change',()=>{ if(!expSettings)return; expSettings[el.dataset.expn]=parseFloat(el.value)||0; saveExpedition(); }));
  $$('[data-exps]').forEach(el=>el.addEventListener('change',()=>{ if(!expSettings)return; expSettings[el.dataset.exps]=el.value; saveExpedition(); }));
}

/* ── Automation tab ── */
let autoCfg=null, autoTel=null, autoWired=false, autoSaveTimer=null;
let autoBuffInputOpen=false, autoLastBuffListKey='', autoLastHotbarHtml='', autoLastLogHtml='', autoLastProfileSelHtml='';

function autoNewId(){ return Math.random().toString(36).slice(2,10); }
function autoBadgeClass(st, killed){
  if(killed || /KILLED/i.test(st)) return 'kill';
  if(/^armed|^fired/i.test(st)) return 'ok';
  if(/^paused|^on cooldown|^rule cd|^waiting/i.test(st)) return 'warn';
  return 'off';
}
function ensureAutoShape(cfg){
  cfg = cfg || {};
  if(!Array.isArray(cfg.profiles)) cfg.profiles = [];
  if(!cfg.profiles.length) cfg.profiles.push({id:'default',name:'Default',rules:Array.isArray(cfg.rules)?cfg.rules:[]});
  if(typeof cfg.activeProfileId !== 'string') cfg.activeProfileId = '';
  if(!cfg.characterProfiles || typeof cfg.characterProfiles !== 'object') cfg.characterProfiles = {};
  delete cfg.rules;
  return cfg;
}
function getActiveProfile(){
  if(!autoCfg || !autoCfg.activeProfileId) return null;
  return (autoCfg.profiles||[]).find(p=>p.id===autoCfg.activeProfileId) || null;
}
function getActiveRules(){
  const p = getActiveProfile();
  if(!p) return [];
  if(!Array.isArray(p.rules)) p.rules = [];
  return p.rules;
}
async function pollAutomation(full){
  try{
    const d = await getJSON('/api/automation');
    const prevId = autoCfg?.activeProfileId;
    const srvCfg = ensureAutoShape(d.settings);
    const charSwitched = !full && autoCfg && srvCfg.activeProfileId !== prevId && document.activeElement?.id !== 'autoProfileSel';
    if(full || !autoCfg || charSwitched) autoCfg = srvCfg;
    autoTel = d.telemetry || null;
    renderAutomationLive();
    if(full || charSwitched) renderAutomationControls();
  }catch(e){}
}
function scheduleAutoSave(immediate){
  clearTimeout(autoSaveTimer);
  if(immediate) saveAutomation();
  else autoSaveTimer = setTimeout(saveAutomation, 200);
}
async function saveAutomation(){
  if(!autoCfg) return;
  try{
    const r = await fetch('/api/automation',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(autoCfg)});
    const d = await r.json();
    if(d.settings?.characterProfiles) autoCfg.characterProfiles = d.settings.characterProfiles;
    if(d.telemetry) autoTel = d.telemetry;
    renderAutomationLive();
    renderAutoProfileBar(false);
    const m = $('#savedMsgAuto');
    if(m){ m.classList.add('show'); setTimeout(()=>m.classList.remove('show'), 1200); }
  }catch(e){}
}
function renderAutomationControls(){
  if(!autoCfg) return;
  const e=$('#autoEnabled'); if(e) e.checked = !!autoCfg.enabled;
  const p=$('#autoPausePanels'); if(p) p.checked = autoCfg.pauseWhenPanelsOpen !== false;
  const t=$('#autoAllowTown'); if(t) t.checked = !!autoCfg.allowInHideoutOrTown;
  const sp=$('#autoSpacing'); if(sp) sp.value = autoCfg.globalMinSpacingMs ?? 150;
  renderAutoProfileBar(true);
  renderAutomationRules();
}
function renderAutoProfileBar(syncNameInput){
  if(!autoCfg) return;
  const sel = $('#autoProfileSel');
  const nameIn = $('#autoProfileName');
  const dupBtn = $('#autoProfileDup');
  const delBtn = $('#autoProfileDel');
  const note = $('#autoProfileCharNote');
  const prof = getActiveProfile();

  if(sel && document.activeElement !== sel){
    const optsHtml = ['<option value="">— None (paused for this character) —</option>']
      .concat((autoCfg.profiles||[]).map(p=>{
        const cnt = (p.rules||[]).length;
        const s = p.id === autoCfg.activeProfileId ? ' selected' : '';
        return '<option value="'+esc(p.id)+'"'+s+'>'+esc(p.name)+' ('+cnt+' rule'+(cnt===1?'':'s')+')</option>';
      })).join('');
    if(optsHtml !== autoLastProfileSelHtml){
      autoLastProfileSelHtml = optsHtml;
      sel.innerHTML = optsHtml;
    }
    sel.value = prof ? prof.id : '';
  }
  if(nameIn){
    nameIn.disabled = !prof;
    if(syncNameInput && document.activeElement !== nameIn) nameIn.value = prof ? prof.name : '';
    if(!prof) nameIn.value = '';
  }
  if(dupBtn) dupBtn.disabled = !prof;
  if(delBtn) delBtn.disabled = !prof;

  if(note){
    const ch = autoTel?.characterName || state?.charName || '';
    if(!ch) note.textContent = '';
    else if(prof) note.innerHTML = '<span style="color:#66e066">Auto-selected for <b>'+esc(ch)+'</b></span>';
    else note.innerHTML = '<span style="color:#ffd24d"><b>'+esc(ch)+'</b> has no profile &mdash; paused</span>';
  }
}
function renderAutomationLive(){
  const tel = autoTel || {};
  const badge = $('#autoGlobalBadge');
  if(badge){
    const st = tel.globalStatus || (autoCfg?.enabled ? 'waiting' : 'OFF');
    badge.textContent = st;
    badge.className = 'auto-badge ' + autoBadgeClass(st, tel.killSwitchTripped);
  }
  const kb = $('#autoKillBtn');
  if(kb){
    kb.textContent = tel.killSwitchTripped ? 'Resume (F8 Killed)' : 'F8 Kill-Switch';
    kb.style.borderColor = tel.killSwitchTripped ? '#ff6666' : '';
    kb.style.color = tel.killSwitchTripped ? '#ff6666' : '';
  }

  // Hotbar strip (diffed to avoid unnecessary DOM rebuilds)
  const skills = tel.hotbarSkills || [];
  const hTag = $('#autoHotbarTag');
  if(hTag) hTag.textContent = tel.inGame ? `· ${skills.length} bound skill(s)` : '· not in game';
  const strip = $('#autoHotbarStrip');
  if(strip){
    let html;
    if(!tel.inGame){
      html = '<span style="opacity:.65;font-size:12px">Enter the game to inspect your live hotbar skills.</span>';
    } else if(!skills.length){
      html = '<span style="opacity:.65;font-size:12px">No bound hotbar skills detected.</span>';
    } else {
      html = skills.map(sk=>{
        const cdTxt = sk.isOnCooldown ? 'ON CD' : (sk.maxUses>1 ? `Ready (${sk.remainingUses}/${sk.maxUses})` : 'Ready');
        const cdCls = sk.isOnCooldown ? 'warn' : 'ok';
        const luTxt = sk.lastUsedSec != null ? ` · ${sk.lastUsedSec.toFixed(1)}s ago` : '';
        return '<div class="auto-slot">'
          + '<span class="auto-key">' + esc(sk.keyLabel||'?') + '</span>'
          + '<div><b>' + esc(sk.displayName||sk.internalName) + '</b>'
          + '<div style="font-size:11px;color:var(--muted)">' + esc(sk.internalName) + luTxt + '</div></div>'
          + '<span class="auto-badge ' + cdCls + '">' + cdTxt + '</span>'
          + '<button class="auto-btn" data-add-skill="' + esc(sk.internalName) + '" data-add-disp="' + esc(sk.displayName) + '">+ Rule</button>'
          + '</div>';
      }).join('');
    }
    if(html !== autoLastHotbarHtml){
      autoLastHotbarHtml = html;
      strip.innerHTML = html;
      strip.querySelectorAll('[data-add-skill]').forEach(btn=>{
        btn.onclick = ()=>addRuleForSkill(btn.dataset.addSkill, btn.dataset.addDisp);
      });
    }
  }

  // Session buff history (most recently triggered first):
  // - Never mutate #autoBuffList while a buff input dropdown is open (repopulates on close).
  // - Never mutate #autoBuffStrip while the <details> drawer is open (repopulates on close & reopen).
  const seenBuffs = getOrderedSeenBuffs();
  const activeCount = (tel.buffs || []).length;
  const bc = $('#autoBuffCount');
  if(bc) bc.textContent = `${activeCount} active · ${seenBuffs.length} seen`;
  syncAutoBuffDatalist(false);
  const det = $('#autoBuffDetails');
  if(det && !det.open) renderAutoBuffStrip();

  // Patch live per-rule badges without disturbing focused inputs
  renderAutoProfileBar(false);
  const rMap = new Map((tel.rules || []).map(r=>[r.id, r]));
  $$('[data-rule-card]').forEach(card=>{
    const id = card.dataset.ruleCard;
    const rt = rMap.get(id);
    const sb = card.querySelector('[data-rule-status]');
    const mb = card.querySelector('[data-rule-meta]');
    if(sb && rt){
      sb.textContent = rt.status || '—';
      sb.className = 'auto-badge ' + autoBadgeClass(rt.status||'', tel.killSwitchTripped);
    }
    if(mb && rt){
      const keyPart = rt.resolvedKey ? `[${rt.resolvedKey}]` : '[no key]';
      const luPart = rt.lastUsedSec != null ? ` · last used ${rt.lastUsedSec.toFixed(1)}s ago` : '';
      const cntPart = rt.fireCount > 0 ? ` · fired ×${rt.fireCount}` : '';
      mb.textContent = `${keyPart}${luPart}${cntPart}`;
    }
    card.classList.toggle('paused', !!(rt && !rt.onHotbar));
  });

  // Recent activity log (diffed)
  const log = $('#autoFireLog');
  const fires = tel.recentFires || [];
  if(log){
    const logHtml = !fires.length ? 'No automated casts yet.'
      : '<table style="width:100%;border-collapse:collapse;font-size:12px">'
        + '<tr style="border-bottom:1px solid var(--border);opacity:.7;text-align:left"><th style="padding:3px 6px">Time</th><th style="padding:3px 6px">Skill / Rule</th><th style="padding:3px 6px">Key</th><th style="padding:3px 6px">Trigger</th></tr>'
        + fires.map(f=>'<tr style="border-bottom:1px solid rgba(255,255,255,.05)">'
          + '<td style="padding:3px 6px;font-family:monospace;opacity:.75">'+esc(f.timeUtc)+'</td>'
          + '<td style="padding:3px 6px"><b>'+esc(f.skillName)+'</b>'+(f.ruleName&&f.ruleName!==f.skillName?' <span style="opacity:.65">('+esc(f.ruleName)+')</span>':'')+'</td>'
          + '<td style="padding:3px 6px"><span class="auto-key">'+esc(f.key)+'</span></td>'
          + '<td style="padding:3px 6px;color:#81c995">'+esc(f.reason)+'</td></tr>').join('')
        + '</table>';
    if(logHtml !== autoLastLogHtml){ autoLastLogHtml = logHtml; log.innerHTML = logHtml; }
  }
}

function getOrderedSeenBuffs(){
  const sb = autoTel?.seenBuffs;
  if(Array.isArray(sb) && sb.length) return sb;
  return (autoTel?.buffs || []).map(b=>({name:b.name, active:true, isInfinite:b.isInfinite, timer:b.timer, charges:b.charges, lastActivatedSecAgo:0}));
}

function syncAutoBuffDatalist(force){
  if(!force && (autoBuffInputOpen || document.activeElement?.getAttribute?.('list') === 'autoBuffList')) return;
  const dl = $('#autoBuffList');
  if(!dl) return;
  const list = getOrderedSeenBuffs();
  const key = list.map(b=>b.name).join('\n');
  if(!force && key === autoLastBuffListKey) return;
  autoLastBuffListKey = key;
  dl.innerHTML = list.map(b=>'<option value="'+esc(b.name)+'"></option>').join('');
}

function renderAutoBuffStrip(){
  const bs = $('#autoBuffStrip');
  if(!bs) return;
  const list = getOrderedSeenBuffs();
  if(!list.length){
    bs.innerHTML = '<span style="opacity:.6;font-size:11px">No buffs seen yet this session.</span>';
    return;
  }
  bs.innerHTML = list.map(b=>{
    const meta = b.active
      ? (b.isInfinite ? 'active · perm' : `active · ${b.timer.toFixed(1)}s`) + (b.charges > 1 ? ` ×${b.charges}` : '')
      : `seen ${Math.round(b.lastActivatedSecAgo)}s ago`;
    const style = b.active ? 'border-color:rgba(102,224,102,.4)' : 'opacity:.68';
    return '<span class="auto-buff" style="'+style+'" data-copy-buff="'+esc(b.name)+'" title="Click to copy buff name">'+esc(b.name)+' <span style="opacity:.65">('+meta+')</span></span>';
  }).join('');
  bs.querySelectorAll('[data-copy-buff]').forEach(el=>{
    el.onclick = ()=>{ navigator.clipboard?.writeText(el.dataset.copyBuff).catch(()=>{}); el.style.borderColor='#66e066'; setTimeout(()=>el.style.borderColor='',600); };
  });
}

function buildSkillOptionsHtml(curInternal, curDisplay){
  const hotbar = autoTel?.hotbarSkills || [];
  const seen = autoTel?.seenSkills || [];
  const curLow = (curInternal || '').toLowerCase();
  const inBar = hotbar.some(s=>s.internalName.toLowerCase()===curLow);
  const inSeen = seen.some(s=>s.internalName.toLowerCase()===curLow);
  const opts = [];
  if(!curInternal) opts.push('<option value="">— Select hotbar skill —</option>');
  if(curInternal && !inBar && !inSeen)
    opts.push('<option value="'+esc(curInternal)+'" data-disp="'+esc(curDisplay||curInternal)+'" selected>'+esc(curDisplay||curInternal)+' (off bar — paused)</option>');
  // Hotbar skills sorted most-recently-used first (tie-broken by slot order)
  const sortedBar = [...hotbar].sort((a,b)=>{
    const au = a.lastUsedSec != null ? a.lastUsedSec : 1e9;
    const bu = b.lastUsedSec != null ? b.lastUsedSec : 1e9;
    return au !== bu ? au - bu : a.slotIndex - b.slotIndex;
  });
  if(sortedBar.length){
    opts.push('<optgroup label="On Hotbar">' + sortedBar.map(s=>{
      const sel = s.internalName.toLowerCase()===curLow ? ' selected' : '';
      return '<option value="'+esc(s.internalName)+'" data-disp="'+esc(s.displayName)+'"'+sel+'>['+esc(s.keyLabel)+'] '+esc(s.displayName)+'</option>';
    }).join('') + '</optgroup>');
  }
  const offBarSeen = seen.filter(s=>!s.onHotbar);
  if(offBarSeen.length){
    opts.push('<optgroup label="Seen Earlier This Session (off bar)">' + offBarSeen.map(s=>{
      const sel = s.internalName.toLowerCase()===curLow ? ' selected' : '';
      return '<option value="'+esc(s.internalName)+'" data-disp="'+esc(s.displayName)+'"'+sel+'>'+esc(s.displayName)+' (off bar)</option>';
    }).join('') + '</optgroup>');
  }
  return opts.join('');
}

function addRuleForSkill(internalName, displayName, presetConds){
  autoCfg = ensureAutoShape(autoCfg);
  let prof = getActiveProfile();
  if(!prof){
    const ch = autoTel?.characterName || state?.charName || '';
    const pname = ch || ('Profile ' + ((autoCfg.profiles||[]).length + 1));
    prof = { id: autoNewId(), name: pname, rules: [] };
    autoCfg.profiles.push(prof);
    autoCfg.activeProfileId = prof.id;
    renderAutoProfileBar(true);
  }
  const defConds = presetConds || (
    /convalescence/i.test(internalName||'')
      ? [{type:'EsPct',op:'<',value:50,text:'',rarity:'Unique',range:60,minCount:1,targetableOnly:true}]
      : [{type:'NearbyEnemies',op:'>=',value:1,text:'',rarity:'Rare+',range:65,minCount:1,targetableOnly:true},
         {type:'TimeSinceUsedSec',op:'>=',value:6,text:'',rarity:'Any',range:60,minCount:1,targetableOnly:true}]
  );
  prof.rules.push({
    id: autoNewId(),
    name: displayName || internalName || 'New Rule',
    enabled: true,
    skillInternalName: internalName || '',
    skillDisplayName: displayName || internalName || '',
    keyOverride: '',
    cooldownMs: 1000,
    matchMode: 'All',
    requireCanBeUsed: true,
    conditions: defConds
  });
  renderAutoProfileBar(false);
  renderAutomationRules();
  saveAutomation();
}

function renderAutomationRules(){
  const host = $('#autoRulesList');
  if(!host || !autoCfg) return;
  const prof = getActiveProfile();
  if(!prof){
    const ch = autoTel?.characterName || state?.charName || '';
    const who = ch ? '<b>'+esc(ch)+'</b>' : 'this character';
    host.innerHTML = '<div style="padding:14px;opacity:.8;font-size:12px">No profile selected for '+who+'. Pick an existing profile above or click <b>+ New</b> (or <b>+ Rule</b> on any hotbar skill) to assign one &mdash; automation stays paused until a profile is selected.</div>';
    return;
  }
  const rules = getActiveRules();
  const rMap = new Map((autoTel?.rules || []).map(r=>[r.id, r]));

  if(!rules.length){
    host.innerHTML = '<div style="padding:14px;opacity:.7;font-size:12px">No rules in <b>'+esc(prof.name)+'</b> yet. Click <b>+ Rule</b> on any hotbar skill above, or use a preset button.</div>';
    return;
  }

  host.innerHTML = rules.map((r, ri)=>{
    const rt = rMap.get(r.id);
    const st = rt?.status || (r.enabled ? 'armed' : 'disabled');
    const stCls = autoBadgeClass(st, autoTel?.killSwitchTripped);
    const optsHtml = buildSkillOptionsHtml(r.skillInternalName, r.skillDisplayName);

    const condHtml = (r.conditions||[]).map((c, ci)=>renderAutoCondRow(ri, ci, c)).join('');
    return '<div class="auto-rule'+(rt && !rt.onHotbar ? ' paused' : '')+'" data-rule-card="'+esc(r.id)+'" data-ri="'+ri+'">'
      + '<div class="auto-rule-hdr">'
        + '<input type="checkbox" data-rf="enabled"'+(r.enabled?' checked':'')+' title="Enable rule">'
        + '<select data-rf="skill" style="min-width:190px">'+optsHtml+'</select>'
        + '<input type="text" data-rf="name" value="'+esc(r.name||'')+'" placeholder="Rule label" style="width:140px">'
        + '<span class="auto-badge '+stCls+'" data-rule-status>'+esc(st)+'</span>'
        + '<span style="font-size:11px;color:var(--muted)" data-rule-meta></span>'
        + '<span style="margin-left:auto;display:flex;gap:4px">'
          + '<button class="auto-btn" data-ra="up" title="Move up">&#9650;</button>'
          + '<button class="auto-btn" data-ra="down" title="Move down">&#9660;</button>'
          + '<button class="auto-btn danger" data-ra="del" title="Delete rule">Delete</button>'
        + '</span>'
      + '</div>'
      + '<div class="auto-rule-sub">'
        + '<label>Match <select data-rf="matchMode">'
          + '<option value="All"'+(r.matchMode!=='Any'?' selected':'')+'>ALL conditions (AND)</option>'
          + '<option value="Any"'+(r.matchMode==='Any'?' selected':'')+'>ANY condition (OR)</option>'
        + '</select></label>'
        + '<label>Rule CD (ms) <input type="number" min="100" max="600000" step="100" data-rf="cooldownMs" value="'+(r.cooldownMs??1000)+'" style="width:78px"></label>'
        + '<label>Key override <input type="text" data-rf="keyOverride" value="'+esc(r.keyOverride||'')+'" placeholder="Auto (hotbar)" style="width:98px" title="Leave blank to automatically use the skill\'s live hotbar keybind"></label>'
        + '<label style="display:inline-flex;align-items:center;gap:4px;cursor:pointer"><input type="checkbox" data-rf="requireCanBeUsed"'+(r.requireCanBeUsed!==false?' checked':'')+'> Require skill off cooldown</label>'
      + '</div>'
      + '<div class="auto-conds">'+condHtml+'</div>'
      + '<button class="auto-btn" data-ra="addCond">+ Add Condition</button>'
      + '</div>';
  }).join('');

  // Bind rule & condition handlers (always resolve rule/cond fresh from active profile on event)
  host.querySelectorAll('[data-rule-card]').forEach(card=>{
    const ri = parseInt(card.dataset.ri, 10);

    card.querySelectorAll('[data-rf]').forEach(el=>{
      const f = el.dataset.rf;
      const ev = (el.type==='text'||el.type==='number') ? 'input' : 'change';
      el.addEventListener(ev, ()=>{
        const rule = getActiveRules()[ri];
        if(!rule) return;
        if(f==='enabled') rule.enabled = el.checked;
        else if(f==='requireCanBeUsed') rule.requireCanBeUsed = el.checked;
        else if(f==='name') rule.name = el.value;
        else if(f==='keyOverride') rule.keyOverride = el.value;
        else if(f==='cooldownMs') rule.cooldownMs = parseInt(el.value,10) || 1000;
        else if(f==='matchMode') rule.matchMode = el.value;
        else if(f==='skill'){
          rule.skillInternalName = el.value;
          const opt = el.options[el.selectedIndex];
          rule.skillDisplayName = opt?.dataset?.disp || el.value;
          if(!rule.name || rule.name==='New Rule') rule.name = rule.skillDisplayName;
        }
        scheduleAutoSave(ev==='change');
      });
    });

    card.querySelectorAll('[data-ra]').forEach(btn=>{
      btn.onclick = ()=>{
        const list = getActiveRules();
        const rule = list[ri];
        if(!rule) return;
        const a = btn.dataset.ra;
        if(a==='del'){ list.splice(ri,1); renderAutoProfileBar(false); renderAutomationRules(); saveAutomation(); }
        else if(a==='up' && ri>0){ const x=list[ri]; list[ri]=list[ri-1]; list[ri-1]=x; renderAutomationRules(); saveAutomation(); }
        else if(a==='down' && ri<list.length-1){ const x=list[ri]; list[ri]=list[ri+1]; list[ri+1]=x; renderAutomationRules(); saveAutomation(); }
        else if(a==='addCond'){
          if(!Array.isArray(rule.conditions)) rule.conditions = [];
          rule.conditions.push({type:'EsPct',op:'<',value:50,text:'',rarity:'Unique',range:60,minCount:1,targetableOnly:true});
          renderAutomationRules(); saveAutomation();
        }
      };
    });

    card.querySelectorAll('[data-ci]').forEach(row=>{
      const ci = parseInt(row.dataset.ci, 10);
      row.querySelectorAll('[data-cf]').forEach(el=>{
        const f = el.dataset.cf;
        const ev = (el.type==='text'||el.type==='number') ? 'input' : 'change';
        el.addEventListener(ev, ()=>{
          const cond = getActiveRules()[ri]?.conditions?.[ci];
          if(!cond) return;
          if(f==='type'){
            cond.type = el.value;
            if(cond.type==='TimeSinceUsedSec'){ cond.op='>='; if(!cond.value) cond.value=5; }
            else if(cond.type==='SkillCanBeUsed'){ cond.op='=='; cond.value=1; }
            else if(cond.type==='LifePct'||cond.type==='EsPct'||cond.type==='ManaPct'){ cond.op='<'; if(cond.value<=0||cond.value>100) cond.value=50; }
            else if(cond.type==='HasBuff'){ cond.value=0; }
            renderAutomationRules(); saveAutomation(); return;
          }
          if(f==='op') cond.op = el.value;
          else if(f==='value') cond.value = parseFloat(el.value) || 0;
          else if(f==='text') cond.text = el.value;
          else if(f==='rarity') cond.rarity = el.value;
          else if(f==='range') cond.range = parseFloat(el.value) || 60;
          else if(f==='minCount') cond.minCount = parseInt(el.value,10) || 1;
          else if(f==='targetableOnly') cond.targetableOnly = el.checked;
          scheduleAutoSave(ev==='change');
        });
      });
      row.querySelector('[data-cdel]')?.addEventListener('click', ()=>{
        const rule = getActiveRules()[ri];
        if(!rule || !Array.isArray(rule.conditions)) return;
        rule.conditions.splice(ci, 1);
        renderAutomationRules(); saveAutomation();
      });
    });
  });

  renderAutomationLive();
}

function renderAutoCondRow(ri, ci, c){
  const types = [
    ['EsPct','Energy Shield %'],
    ['LifePct','Life %'],
    ['ManaPct','Mana %'],
    ['TimeSinceUsedSec','Time Since Used (sec)'],
    ['NearbyEnemies','Nearby Enemies'],
    ['MissingBuff','Missing Player Buff'],
    ['HasBuff','Has Player Buff'],
    ['SkillCanBeUsed','Skill Can Be Used']
  ];
  const typeSel = '<select data-cf="type">' + types.map(([k,l])=>'<option value="'+k+'"'+(c.type===k?' selected':'')+'>'+l+'</option>').join('') + '</select>';
  const opSel = (ops)=>'<select data-cf="op">' + ops.map(o=>'<option value="'+o+'"'+(c.op===o?' selected':'')+'>'+o+'</option>').join('') + '</select>';

  let body = '';
  if(c.type==='EsPct' || c.type==='LifePct' || c.type==='ManaPct'){
    body = opSel(['<','<=','>','>=']) + ' <input type="number" min="0" max="100" step="1" data-cf="value" value="'+(c.value??50)+'" style="width:66px"> %';
  } else if(c.type==='TimeSinceUsedSec'){
    body = opSel(['>=','>','<=','<']) + ' <input type="number" min="0" max="600" step="0.5" data-cf="value" value="'+(c.value??5)+'" style="width:68px"> sec';
  } else if(c.type==='SkillCanBeUsed'){
    body = '<select data-cf="value"><option value="1"'+(c.value>=0.5?' selected':'')+'>Ready (off cooldown)</option><option value="0"'+(c.value<0.5?' selected':'')+'>On cooldown</option></select>';
  } else if(c.type==='NearbyEnemies'){
    const rarities = ['Any','Magic+','Rare+','Unique'];
    body = 'Rarity <select data-cf="rarity">' + rarities.map(x=>'<option value="'+x+'"'+(c.rarity===x?' selected':'')+'>'+x+'</option>').join('') + '</select>'
      + ' Count &ge; <input type="number" min="1" max="50" data-cf="minCount" value="'+(c.minCount??1)+'" style="width:54px">'
      + ' Range &le; <input type="number" min="5" max="250" step="5" data-cf="range" value="'+(c.range??60)+'" style="width:64px">g'
      + ' <label style="display:inline-flex;align-items:center;gap:3px;cursor:pointer"><input type="checkbox" data-cf="targetableOnly"'+(c.targetableOnly!==false?' checked':'')+'> Targetable only</label>';
  } else if(c.type==='MissingBuff'){
    body = 'Buff <input type="text" list="autoBuffList" data-cf="text" value="'+esc(c.text||'')+'" placeholder="buff internal name" style="width:200px">';
  } else if(c.type==='HasBuff'){
    body = 'Buff <input type="text" list="autoBuffList" data-cf="text" value="'+esc(c.text||'')+'" placeholder="buff internal name" style="width:190px">'
      + ' Remaining &le; <input type="number" min="0" max="300" step="0.5" data-cf="value" value="'+(c.value??0)+'" style="width:62px" title="0 = any active duration; >0 = refresh when remaining seconds <= N"> s <span style="opacity:.6">(0 = any)</span>';
  }
  return '<div class="auto-cond" data-ci="'+ci+'">'
    + typeSel + body
    + '<button class="auto-btn danger" data-cdel style="margin-left:auto" title="Remove condition">&times;</button>'
    + '</div>';
}

function wireAutomation(){
  if(autoWired) return; autoWired=true;
  // Freeze #autoBuffList while any buff autocomplete input is open; repopulate on close!
  const rulesHost = $('#autoRulesList');
  if(rulesHost){
    rulesHost.addEventListener('focusin', e=>{
      if(e.target?.getAttribute?.('list') === 'autoBuffList') autoBuffInputOpen = true;
    });
    rulesHost.addEventListener('focusout', e=>{
      if(e.target?.getAttribute?.('list') === 'autoBuffList'){
        autoBuffInputOpen = false;
        syncAutoBuffDatalist(true);
      }
      if(e.target?.dataset?.rf === 'skill'){
        const card = e.target.closest('[data-rule-card]');
        const ri = card ? parseInt(card.dataset.ri, 10) : -1;
        const rule = ri >= 0 ? getActiveRules()[ri] : null;
        if(rule) e.target.innerHTML = buildSkillOptionsHtml(rule.skillInternalName, rule.skillDisplayName);
      }
    });
  }
  // Profile controls
  $('#autoProfileSel')?.addEventListener('change', e=>{
    if(!autoCfg) return;
    autoCfg.activeProfileId = e.target.value || '';
    renderAutoProfileBar(true);
    renderAutomationRules();
    saveAutomation();
  });
  $('#autoProfileName')?.addEventListener('input', e=>{
    const prof = getActiveProfile();
    if(!prof) return;
    prof.name = e.target.value;
    renderAutoProfileBar(false);
    scheduleAutoSave(false);
  });
  $('#autoProfileName')?.addEventListener('blur', ()=>{
    const prof = getActiveProfile();
    if(!prof) return;
    if(!prof.name || !prof.name.trim()) prof.name = 'Unnamed Profile';
    renderAutoProfileBar(true);
    saveAutomation();
  });
  $('#autoProfileNew')?.addEventListener('click', ()=>{
    autoCfg = ensureAutoShape(autoCfg);
    const ch = autoTel?.characterName || state?.charName || '';
    const existing = new Set((autoCfg.profiles||[]).map(p=>p.name.toLowerCase()));
    let base = ch && !existing.has(ch.toLowerCase()) ? ch : ('Profile ' + (autoCfg.profiles.length + 1));
    let n = base, k = 2;
    while(existing.has(n.toLowerCase())) n = base + ' ' + (k++);
    const p = { id: autoNewId(), name: n, rules: [] };
    autoCfg.profiles.push(p);
    autoCfg.activeProfileId = p.id;
    renderAutoProfileBar(true);
    renderAutomationRules();
    saveAutomation();
    $('#autoProfileName')?.focus();
    $('#autoProfileName')?.select();
  });
  $('#autoProfileDup')?.addEventListener('click', ()=>{
    const src = getActiveProfile();
    if(!src) return;
    const clonedRules = (src.rules || []).map(r => ({
      ...r,
      id: autoNewId(),
      conditions: (r.conditions || []).map(c => ({...c}))
    }));
    const p = { id: autoNewId(), name: src.name + ' (Copy)', rules: clonedRules };
    autoCfg.profiles.push(p);
    autoCfg.activeProfileId = p.id;
    renderAutoProfileBar(true);
    renderAutomationRules();
    saveAutomation();
    $('#autoProfileName')?.focus();
    $('#autoProfileName')?.select();
  });
  $('#autoProfileDel')?.addEventListener('click', ()=>{
    const prof = getActiveProfile();
    if(!prof) return;
    if((prof.rules||[]).length > 0 && !confirm(`Delete profile "${prof.name}" (${prof.rules.length} rule(s))?`)) return;
    autoCfg.profiles = (autoCfg.profiles||[]).filter(p=>p.id!==prof.id);
    if(!autoCfg.profiles.length) autoCfg.profiles.push({id:'default',name:'Default',rules:[]});
    autoCfg.activeProfileId = '';
    renderAutoProfileBar(true);
    renderAutomationRules();
    saveAutomation();
  });
  // Repopulate the collapsible Session Buffs drawer only when opened (stays frozen while open)
  $('#autoBuffDetails')?.addEventListener('toggle', e=>{
    if(e.target.open) renderAutoBuffStrip();
  });
  $('#autoEnabled')?.addEventListener('change', e=>{ if(!autoCfg)return; autoCfg.enabled=e.target.checked; saveAutomation(); });
  $('#autoPausePanels')?.addEventListener('change', e=>{ if(!autoCfg)return; autoCfg.pauseWhenPanelsOpen=e.target.checked; saveAutomation(); });
  $('#autoAllowTown')?.addEventListener('change', e=>{ if(!autoCfg)return; autoCfg.allowInHideoutOrTown=e.target.checked; saveAutomation(); });
  $('#autoSpacing')?.addEventListener('input', e=>{ if(!autoCfg)return; autoCfg.globalMinSpacingMs=parseInt(e.target.value,10)||150; scheduleAutoSave(false); });
  $('#autoKillBtn')?.addEventListener('click', async ()=>{
    try{ await fetch('/api/automation/killswitch',{method:'POST',headers:{'Content-Type':'application/json'},body:'{}'}); pollAutomation(false); }catch(e){}
  });
  $('#autoAddRule')?.addEventListener('click', ()=>{
    const first = (autoTel?.hotbarSkills||[])[0];
    addRuleForSkill(first?.internalName||'', first?.displayName||'');
  });
  $('#autoPresetEs')?.addEventListener('click', ()=>{
    const sk = (autoTel?.hotbarSkills||[]).find(s=>/convalescence/i.test(s.internalName)) || (autoTel?.hotbarSkills||[])[0];
    addRuleForSkill(sk?.internalName||'', sk?.displayName||'ES Emergency', [
      {type:'EsPct',op:'<',value:50,text:'',rarity:'Unique',range:60,minCount:1,targetableOnly:true}
    ]);
  });
  $('#autoPresetUnique')?.addEventListener('click', ()=>{
    const sk = (autoTel?.hotbarSkills||[]).find(s=>/vulnerability|curse|offering/i.test(s.internalName)) || (autoTel?.hotbarSkills||[])[0];
    addRuleForSkill(sk?.internalName||'', sk?.displayName||'Unique Nearby', [
      {type:'NearbyEnemies',op:'>=',value:1,text:'',rarity:'Unique',range:70,minCount:1,targetableOnly:true},
      {type:'TimeSinceUsedSec',op:'>=',value:8,text:'',rarity:'Any',range:60,minCount:1,targetableOnly:true}
    ]);
  });
  $('#autoPresetBuff')?.addEventListener('click', ()=>{
    const sk = (autoTel?.hotbarSkills||[])[0];
    addRuleForSkill(sk?.internalName||'', sk?.displayName||'Keep Buff Up', [
      {type:'MissingBuff',op:'==',value:0,text:'',rarity:'Any',range:60,minCount:1,targetableOnly:true},
      {type:'TimeSinceUsedSec',op:'>=',value:4,text:'',rarity:'Any',range:60,minCount:1,targetableOnly:true}
    ]);
  });
}

/* ── Voidtools Everything-style Instant Search Engine ───────────────────────────
   Syntax:
     space         AND  (fire resist)
     |             OR   (fire | cold, higher precedence than space — matches Everything default)
     !             NOT  (!hide, !"hp bar", !<a | b>)
     "..."         exact phrase with spaces
     *  ?          wildcards (* = any chars, ? = single char)
     <...> / (...) grouping (<minion bar> | <char stats>)
     Modifiers (chainable, e.g. case:ww:ES):
       case: / cs:           case-sensitive
       nocase:               case-insensitive
       ww: / wholeword:      whole word match
       exact:                exact match (whole text or single line)
       startwith:            starts with term
       endwith:              ends with term
       regex: / re:          regular expression (gracefully ignores invalid partial regex)
   ─────────────────────────────────────────────────────────────────────────────── */
function tokenizeEverything(raw){
  const toks=[], n=raw.length;
  let i=0;
  while(i<n){
    const c=raw[i];
    if(/\s/.test(c)){ i++; continue; }
    if(c==='|'){ toks.push({t:'OR'}); i++; continue; }
    if(c==='<'||c==='('){ toks.push({t:'LP'}); i++; continue; }
    if(c==='>'||c===')'){ toks.push({t:'RP'}); i++; continue; }
    if(c==='!'){ toks.push({t:'NOT'}); i++; continue; }
    if(c==='"'){
      i++; let v='';
      while(i<n && raw[i]!=='"'){
        if(raw[i]==='\\' && i+1<n && raw[i+1]==='"'){ v+='"'; i+=2; }
        else v+=raw[i++];
      }
      if(i<n && raw[i]==='"') i++;
      toks.push({t:'TERM', v, quoted:true});
      continue;
    }
    // Word token; supports modifier:"quoted phrase" (e.g. case:"HP Bar" or ww:"fire resist")
    let v='';
    while(i<n && !/[\s|<>()]/.test(raw[i])){
      if(raw[i]===':' && i+1<n && raw[i+1]==='"'){
        v+=':'; i+=2;
        while(i<n && raw[i]!=='"'){
          if(raw[i]==='\\' && i+1<n && raw[i+1]==='"'){ v+='"'; i+=2; }
          else v+=raw[i++];
        }
        if(i<n && raw[i]==='"') i++;
        break;
      }
      v+=raw[i++];
    }
    if(v.length) toks.push({t:'TERM', v, quoted:false});
  }
  return toks;
}

function escapeRe(s){ return s.replace(/[.*+?^${}()|[\]\\]/g,'\\$&'); }

function compileEverythingTerm(tok){
  let val=tok.v;
  let cs=false, ww=false, exact=false, sw=false, ew=false, isRe=false;
  if(!tok.quoted){
    for(;;){
      const m=/^(case|cs|nocase|ww|wholeword|wfn|exact|startwith|startswith|endwith|endswith|regex|re):(.*)$/i.exec(val);
      if(!m) break;
      const k=m[1].toLowerCase();
      val=m[2];
      if(k==='case'||k==='cs') cs=true;
      else if(k==='nocase') cs=false;
      else if(k==='ww'||k==='wholeword'||k==='wfn') ww=true;
      else if(k==='exact') exact=true;
      else if(k==='startwith'||k==='startswith') sw=true;
      else if(k==='endwith'||k==='endswith') ew=true;
      else if(k==='regex'||k==='re'){ isRe=true; break; } // rest of token is raw regex
    }
  }
  if(!val) return ()=>true; // trailing bare modifier while typing (e.g. "ww:")
  const flags=cs?'':'i';
  if(isRe){
    try{ const re=new RegExp(val, flags); return s=>re.test(s); }
    catch{ return ()=>false; }
  }
  if(exact){
    const target=cs?val.trim():val.trim().toLowerCase();
    return s=>{
      const lines=s.split('\n');
      for(let j=0;j<lines.length;j++){
        const ln=lines[j].trim();
        if((cs?ln:ln.toLowerCase())===target) return true;
      }
      return (cs?s.trim():s.trim().toLowerCase())===target;
    };
  }
  const hasWild=!tok.quoted && (val.includes('*')||val.includes('?'));
  if(hasWild||ww||sw||ew){
    let pat='';
    for(let j=0;j<val.length;j++){
      const ch=val[j];
      if(hasWild && ch==='*') pat+='.*';
      else if(hasWild && ch==='?') pat+='.';
      else pat+=escapeRe(ch);
    }
    if(ww) pat='(?<![A-Za-z0-9_])'+pat+'(?![A-Za-z0-9_])';
    if(sw) pat='(?:^|\\n)\\s*'+pat;
    if(ew) pat=pat+'\\s*(?=$|\\n)';
    try{ const re=new RegExp(pat, flags); return s=>re.test(s); }
    catch{ return ()=>false; }
  }
  if(cs) return s=>s.includes(val);
  const lo=val.toLowerCase();
  return s=>s.toLowerCase().includes(lo);
}

function compileEverythingQuery(raw){
  const q=(raw||'').trim();
  if(!q) return null;
  const toks=tokenizeEverything(q);
  if(!toks.length) return null;
  let pos=0;
  const peek=()=>toks[pos];
  const parseAnd=()=>{
    const items=[];
    while(pos<toks.length && peek().t!=='RP'){
      if(peek().t==='OR'){ pos++; continue; } // ignore stray leading OR
      const node=parseOr();
      if(node) items.push(node);
    }
    if(!items.length) return null;
    if(items.length===1) return items[0];
    return s=>{ for(let i=0;i<items.length;i++) if(!items[i](s)) return false; return true; };
  };
  const parseOr=()=>{
    const left=parseUnary();
    if(!left) return null;
    const alts=[left];
    while(pos<toks.length && peek().t==='OR'){
      pos++;
      if(pos>=toks.length || peek().t==='RP' || peek().t==='OR') break; // trailing "|" while typing
      const rhs=parseUnary();
      if(rhs) alts.push(rhs);
    }
    if(alts.length===1) return alts[0];
    return s=>{ for(let i=0;i<alts.length;i++) if(alts[i](s)) return true; return false; };
  };
  const parseUnary=()=>{
    if(pos>=toks.length) return null;
    if(peek().t==='NOT'){
      pos++;
      if(pos>=toks.length || peek().t==='RP' || peek().t==='OR') return null; // lone "!" while typing
      const inner=parseUnary();
      return inner ? (s=>!inner(s)) : null;
    }
    return parsePrimary();
  };
  const parsePrimary=()=>{
    if(pos>=toks.length) return null;
    const tk=peek();
    if(tk.t==='LP'){
      pos++;
      const inner=parseAnd();
      if(pos<toks.length && peek().t==='RP') pos++;
      return inner;
    }
    if(tk.t==='TERM'){ pos++; return compileEverythingTerm(tk); }
    pos++;
    return null;
  };
  return parseAnd();
}

function qElemText(el){
  if(!el) return '';
  const parts=[el.textContent||''];
  el.querySelectorAll('input[type="text"],input[type="search"],textarea').forEach(inp=>{
    if(inp.value) parts.push(inp.value);
  });
  return parts.join('\n');
}

function qUpdateBar(barKey, query, matched, total, emptyId){
  const bar=$(`[data-qbar="${barKey}"]`); if(!bar) return;
  const active=!!(query && query.trim());
  const clr=bar.querySelector('[data-qclr]');
  const cnt=bar.querySelector('[data-qcnt]');
  if(clr) clr.hidden=!active;
  if(cnt){
    cnt.hidden=!active;
    cnt.textContent=matched+' / '+total;
    cnt.classList.toggle('zero', active && matched===0);
  }
  const emp=emptyId ? $('#'+emptyId) : null;
  if(emp) emp.hidden=!(active && matched===0);
}

function drSearchText(r){
  const parts=[
    r.name||'',
    r.label||'',
    (r.categories&&r.categories.length)?r.categories.join(' '):'any type',
    (r.match||[]).join('\n'),
    (r.mods||[]).join('\n'),
    (r.mods&&r.mods.length)?modRuleSummary(r.mods):'',
    r.rarity||'', r.reaction||'', r.life||'', r.chest||'', r.poi||'', r.encounter||'',
    r.shape||'', r.color||'',
    r.hide?'hide hidden':'show visible',
    r.navigable?'path auto-path navigable':'',
    r.enabled?'enabled on':'disabled off'
  ];
  return parts.filter(Boolean).join('\n');
}

function applyDrSearch(){
  const inp=$('#drSearch'); if(!inp) return;
  const q=inp.value||'';
  const fn=compileEverythingQuery(q);
  const rows=$$('#drList .drrow');
  let matched=0;
  rows.forEach(row=>{
    const i=+row.dataset.i, r=drules[i];
    const ok=!fn || (r ? fn(drSearchText(r)) : fn(row.textContent||''));
    row.classList.toggle('q-hide', !ok);
    if(ok) matched++;
  });
  qUpdateBar('drules', q, matched, rows.length, 'drEmpty');
}

const Q_VIEW_CFG={
  settings:   { input:'#setSearch', empty:'setEmpty' },
  value:      { input:'#valSearch', empty:'valEmpty' },
  expedition: { input:'#expSearch', empty:'expEmpty' }
};

function applyCardSearch(viewName){
  const cfg=Q_VIEW_CFG[viewName]; if(!cfg) return;
  const inp=$(cfg.input); if(!inp) return;
  const sec=$(`section[data-view="${viewName}"]`); if(!sec) return;
  const q=inp.value||'';
  const fn=compileEverythingQuery(q);
  const cards=$$(`section[data-view="${viewName}"] > .panel-grid > .card`);

  if(!fn){
    cards.forEach(card=>{
      card.classList.remove('q-hide');
      card.querySelectorAll('.q-hide').forEach(el=>el.classList.remove('q-hide'));
    });
    qUpdateBar(viewName, '', 0, 0, cfg.empty);
    return;
  }

  let totalItems=0, matchedItems=0;
  cards.forEach(card=>{
    const h3=card.querySelector(':scope > h3');
    const title=(h3?.textContent||'').trim();
    let cardMatched=0;

    // 1. Direct .row entries (settings toggles, weights, hints)
    card.querySelectorAll(':scope > .row').forEach(row=>{
      totalItems++;
      const ok=fn(title+'\n'+qElemText(row));
      row.classList.toggle('q-hide', !ok);
      if(ok){ cardMatched++; matchedItems++; }
    });

    // 2. .hpshared compact label rows (filter individual <label> controls)
    card.querySelectorAll(':scope > .hpshared').forEach(grp=>{
      const labels=[...grp.querySelectorAll(':scope > label')];
      let grpMatched=0;
      labels.forEach(lbl=>{
        totalItems++;
        const ok=fn(title+'\n'+qElemText(lbl));
        lbl.classList.toggle('q-hide', !ok);
        if(ok){ grpMatched++; cardMatched++; matchedItems++; }
      });
      grp.classList.toggle('q-hide', grpMatched===0);
    });

    // 3. .hpgrid 5-column rarity table (headers [0..4] + 5-cell rarity rows)
    card.querySelectorAll(':scope > .hpgrid').forEach(grid=>{
      const kids=[...grid.children];
      let gridMatched=0;
      for(let k=5; k+4<kids.length; k+=5){
        totalItems++;
        const rar=(kids[k+1]?.textContent||'').trim();
        const ok=fn(title+'\n'+rar+'\nOn Rarity Width Border Thick');
        for(let c=0;c<5;c++) kids[k+c].classList.toggle('q-hide', !ok);
        if(ok){ gridMatched++; cardMatched++; matchedItems++; }
      }
      grid.classList.toggle('q-hide', gridMatched===0);
    });

    // 4. Ground Loot category chips (#giCats)
    const giCats=card.querySelector('#giCats');
    if(giCats){
      let chipMatched=0;
      giCats.querySelectorAll('.chip').forEach(ch=>{
        totalItems++;
        const ok=fn(title+'\n'+(ch.textContent||'')+' '+(ch.dataset.gicat||''));
        ch.classList.toggle('q-hide', !ok);
        if(ok){ chipMatched++; cardMatched++; matchedItems++; }
      });
      giCats.classList.toggle('q-hide', chipMatched===0);
    }

    // 5. Vendor & stash highlight rules (#ihRules .mechrow)
    const ihRules=card.querySelector('#ihRules');
    if(ihRules){
      ihRules.querySelectorAll(':scope > .mechrow').forEach(mr=>{
        totalItems++;
        const ok=fn(title+'\n'+qElemText(mr));
        mr.classList.toggle('q-hide', !ok);
        if(ok){ cardMatched++; matchedItems++; }
      });
    }

    // 6. Expedition Bricking / Danger Remnant chips (#expDangerChips)
    const dangerChips=card.querySelector('#expDangerChips');
    if(dangerChips){
      dangerChips.querySelectorAll('button').forEach(btn=>{
        totalItems++;
        const ok=fn(title+'\n'+(btn.textContent||'')+' '+(btn.dataset.warn||''));
        btn.classList.toggle('q-hide', !ok);
        if(ok){ cardMatched++; matchedItems++; }
      });
    }

    // 7. Expedition Remnant Upside Modifiers (#expUpsideTable > div)
    const upside=card.querySelector('#expUpsideTable');
    if(upside){
      upside.querySelectorAll(':scope > div').forEach(div=>{
        totalItems++;
        const key=div.querySelector('[data-rwk]')?.dataset.rwk||'';
        const ok=fn(title+'\n'+(div.textContent||'')+' '+key);
        div.classList.toggle('q-hide', !ok);
        if(ok){ cardMatched++; matchedItems++; }
      });
    }

    // 8. Expedition Live Detected Remnants (#expRemnantsList > div)
    const remList=card.querySelector('#expRemnantsList');
    if(remList && !card.querySelector('#expRemnantsWrap')?.hidden){
      remList.querySelectorAll(':scope > div').forEach(div=>{
        totalItems++;
        const ok=fn(title+'\n'+(div.textContent||''));
        div.classList.toggle('q-hide', !ok);
        if(ok){ cardMatched++; matchedItems++; }
      });
    }

    // 9. Expedition Planner live summary (#expSummary)
    const expSum=card.querySelector('#expSummary');
    if(expSum){
      totalItems++;
      const ok=fn(title+'\n'+(expSum.textContent||''));
      expSum.classList.toggle('q-hide', !ok);
      if(ok){ cardMatched++; matchedItems++; }
    }

    card.classList.toggle('q-hide', cardMatched===0);
  });

  qUpdateBar(viewName, q, matchedItems, totalItems, cfg.empty);
}

function wireInstantSearch(){
  const bind=(barKey, inputSel, applyFn)=>{
    const bar=$(`[data-qbar="${barKey}"]`);
    const inp=$(inputSel);
    if(!bar || !inp) return;
    inp.addEventListener('input', applyFn);
    inp.addEventListener('keydown', e=>{
      if(e.key==='Escape' && inp.value){ inp.value=''; applyFn(); e.stopPropagation(); }
    });
    bar.querySelector('[data-qclr]')?.addEventListener('click', ()=>{
      inp.value=''; applyFn(); inp.focus();
    });
    bar.querySelector('[data-qhelpbtn]')?.addEventListener('click', e=>{
      const help=bar.querySelector('[data-qhelp]');
      if(!help) return;
      help.hidden=!help.hidden;
      e.currentTarget.classList.toggle('on', !help.hidden);
    });
  };
  bind('drules',     '#drSearch',  applyDrSearch);
  bind('settings',   '#setSearch', ()=>applyCardSearch('settings'));
  bind('value',      '#valSearch', ()=>applyCardSearch('value'));
  bind('expedition', '#expSearch', ()=>applyCardSearch('expedition'));
}

wireSettings(); wireHpBars(); wireMinions(); wireCharStats(); wireTerrain(); wireGround(); wireHover(); wireStashValue(); wireMono(); wireExchange(); wireExpedition(); wireAutomation(); wireInstantSearch();
loadIcons().then(()=>{ loadSettings(); loadFilters(); }); // Rules is the default tab
tick(); setInterval(tick, 1000);
checkVersion();
</script>
</body>
</html>
""";
}
