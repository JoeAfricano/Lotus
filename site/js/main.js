/* Lotus site. GSAP + ScrollTrigger + SplitText (animações) e Lenis (rolagem suave). */
(() => {
  'use strict';
  const REPO = 'JoeAfricano/Lotus';
  const RELEASES = `https://github.com/${REPO}/releases`;
  const reduce = window.matchMedia('(prefers-reduced-motion: reduce)').matches;

  /* ---------- Botão Baixar: aponta direto para o instalador da versão mais nova ---------- */
  async function wireDownload() {
    const links = document.querySelectorAll('.js-download');
    const label = document.querySelector('.js-version');
    let info = null;
    try { info = JSON.parse(sessionStorage.getItem('lotus-release') || 'null'); } catch { /* ignore */ }
    if (!info) {
      try {
        const r = await fetch(`https://api.github.com/repos/${REPO}/releases?per_page=10`, { headers: { Accept: 'application/vnd.github+json' } });
        if (r.ok) {
          const list = await r.json();
          for (const rel of list) {
            if (rel.draft) continue;
            const exe = (rel.assets || []).find(a => /^Lotus-Setup-.*\.exe$/i.test(a.name));
            if (exe) { info = { url: exe.browser_download_url, name: rel.name || rel.tag_name, size: exe.size }; break; }
          }
          if (info) sessionStorage.setItem('lotus-release', JSON.stringify(info));
        }
      } catch { /* sem rede: fica o link da página de versões */ }
    }
    if (!info) { links.forEach(a => (a.href = RELEASES)); return; }
    links.forEach(a => { a.href = info.url; a.setAttribute('download', ''); });
    if (label) label.textContent = `${info.name} · ${Math.round(info.size / 1048576)} MB`;
  }
  wireDownload();

  /* ---------- No celular: o botão manda o link para o PC ---------- */
  const isPhone = /Android|iPhone|iPad|iPod/i.test(navigator.userAgent) || (navigator.userAgentData && navigator.userAgentData.mobile);
  if (isPhone) {
    document.documentElement.classList.add('is-phone');
    const pageUrl = 'https://joeafricano.github.io/Lotus/';
    const toast = document.createElement('div');
    toast.className = 'toast'; toast.setAttribute('role', 'status');
    document.body.appendChild(toast);
    const show = msg => { toast.textContent = msg; toast.classList.add('show'); clearTimeout(show.t); show.t = setTimeout(() => toast.classList.remove('show'), 2600); };
    document.querySelectorAll('.js-download').forEach(a => {
      const span = a.querySelector('span');
      if (span) span.textContent = 'Enviar o link para o meu PC';
      const ic = a.querySelector('svg path');
      if (ic) ic.setAttribute('d', 'M12 15V3m0 0L7 8m5-5 5 5M5 12v7a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2v-7');
      else a.textContent = a.classList.contains('btn-small') ? 'Enviar' : 'Enviar para o PC';
      a.addEventListener('click', async e => {
        e.preventDefault();
        const data = { title: 'Lotus', text: 'Lotus: seu PC afinado para jogar. Baixe no computador:', url: pageUrl };
        if (navigator.share) { try { await navigator.share(data); return; } catch (err) { if (err && err.name === 'AbortError') return; } }
        try { await navigator.clipboard.writeText(pageUrl); show('Link copiado! Abra no seu PC para baixar.'); }
        catch { show(pageUrl); }
      });
    });
  }

  /* ---------- Barra do topo fica sólida depois do início ---------- */
  const nav = document.querySelector('.nav');
  const onScroll = () => nav.classList.toggle('solid', window.scrollY > 40);
  window.addEventListener('scroll', onScroll, { passive: true });
  onScroll();

  /* ---------- Animações CSS que só rodam quando aparecem na tela ---------- */
  const io = new IntersectionObserver(entries => {
    entries.forEach(e => e.target.classList.toggle('on', e.isIntersecting));
  }, { threshold: 0.3 });
  document.querySelectorAll('.save-anim, .smartscreen').forEach(el => io.observe(el));

  /* ---------- Pétalas caindo (canvas leve, pausa fora da tela/aba) ---------- */
  function petals() {
    const cv = document.getElementById('petals');
    if (!cv || reduce) return;
    const ctx = cv.getContext('2d');
    let w, h, dpr, list = [], running = true;
    const count = () => (window.innerWidth < 700 ? 10 : 18);
    const resize = () => {
      dpr = Math.min(window.devicePixelRatio || 1, 2);
      w = cv.width = innerWidth * dpr; h = cv.height = innerHeight * dpr;
    };
    const make = (y) => ({
      x: Math.random() * w, y: y ?? -20 * dpr,
      s: (6 + Math.random() * 9) * dpr,
      vy: (0.25 + Math.random() * 0.45) * dpr, vx: (Math.random() - 0.5) * 0.3 * dpr,
      r: Math.random() * 6.28, vr: (Math.random() - 0.5) * 0.012,
      sway: Math.random() * 6.28, a: 0.25 + Math.random() * 0.45,
      hue: Math.random() < 0.7 ? 'rose' : 'gold'
    });
    resize();
    for (let i = 0; i < count(); i++) list.push(make(Math.random() * h));
    addEventListener('resize', resize);
    document.addEventListener('visibilitychange', () => { running = !document.hidden; if (running) requestAnimationFrame(tick); });
    function draw(p) {
      ctx.save();
      ctx.translate(p.x, p.y); ctx.rotate(p.r);
      ctx.globalAlpha = p.a;
      const g = ctx.createLinearGradient(0, -p.s, 0, p.s);
      if (p.hue === 'rose') { g.addColorStop(0, '#ff8cc4'); g.addColorStop(1, '#a8155a'); }
      else { g.addColorStop(0, '#fff3e6'); g.addColorStop(1, '#d49276'); }
      ctx.fillStyle = g;
      ctx.beginPath();
      ctx.moveTo(0, -p.s);
      ctx.bezierCurveTo(p.s * 0.7, -p.s * 0.4, p.s * 0.55, p.s * 0.6, 0, p.s);
      ctx.bezierCurveTo(-p.s * 0.55, p.s * 0.6, -p.s * 0.7, -p.s * 0.4, 0, -p.s);
      ctx.fill();
      ctx.restore();
    }
    function tick() {
      if (!running) return;
      ctx.clearRect(0, 0, w, h);
      for (let i = 0; i < list.length; i++) {
        const p = list[i];
        p.sway += 0.01; p.y += p.vy; p.x += p.vx + Math.sin(p.sway) * 0.35 * dpr; p.r += p.vr;
        if (p.y > h + 30 * dpr) list[i] = make();
        draw(p);
      }
      requestAnimationFrame(tick);
    }
    requestAnimationFrame(tick);
  }
  petals();

  /* ---------- GSAP ---------- */
  function animate() {
    if (!window.gsap || reduce) return;
    const { gsap } = window;
    gsap.registerPlugin(ScrollTrigger, SplitText);

    // Rolagem suave (só em telas com mouse; no celular a rolagem nativa é melhor)
    if (window.Lenis && matchMedia('(pointer: fine)').matches) {
      const lenis = new Lenis({ duration: 1.15, smoothWheel: true, anchors: { offset: -70 } });
      lenis.on('scroll', ScrollTrigger.update);
      gsap.ticker.add(t => lenis.raf(t * 1000));
      gsap.ticker.lagSmoothing(0);
    }

    // Abertura: a flor desabrocha, o título surge letra por letra
    const tl = gsap.timeline({ defaults: { ease: 'expo.out' } });
    tl.from('.halo', { scale: 0.2, opacity: 0, duration: 1.6 }, 0)
      .from('.petal-f', { scaleY: 0, opacity: 0, duration: 1.2 }, 0.1)
      .from('.petal-ml', { rotate: 40, scale: 0.3, opacity: 0, duration: 1.3 }, 0.25)
      .from('.petal-mr', { rotate: -40, scale: 0.3, opacity: 0, duration: 1.3 }, 0.25)
      .from('.petal-bl', { rotate: 55, scale: 0.3, opacity: 0, duration: 1.4 }, 0.4)
      .from('.petal-br', { rotate: -55, scale: 0.3, opacity: 0, duration: 1.4 }, 0.4)
      .from('.core', { scale: 0, opacity: 0, duration: 1, ease: 'back.out(2)' }, 0.75)
      .from('.sparks', { scale: 0.4, opacity: 0, duration: 1.2 }, 0.9);

    document.fonts.ready.then(() => {
      const h1 = document.querySelector('.hero-title');
      h1.classList.add('splitting');
      const title = new SplitText('.hero-title .split', { type: 'words,chars', charsClass: 'char', wordsClass: 'word' });
      tl.from(title.chars, {
        yPercent: 110, opacity: 0, rotateX: -60, stagger: 0.025, duration: 1.1,
        onComplete: () => { title.revert(); h1.classList.remove('splitting'); }
      }, 0.35);
      tl.from('.hero .reveal', { y: 26, opacity: 0, stagger: 0.12, duration: 1 }, 0.9);
      tl.from('.hero-shot', { y: 80, opacity: 0, duration: 1.6 }, 1.1);

      // Títulos das seções surgem palavra por palavra
      gsap.utils.toArray('.split-lines').forEach(el => {
        const s = new SplitText(el, { type: 'words', wordsClass: 'word' });
        gsap.from(s.words, { y: 40, opacity: 0, stagger: 0.06, duration: 1, ease: 'expo.out', scrollTrigger: { trigger: el, start: 'top 85%' } });
      });
      ScrollTrigger.refresh();
    });

    // Print da abertura: começa inclinado e endireita conforme rola
    gsap.fromTo('.frame', { rotateX: 22, scale: 0.92 }, {
      rotateX: 0, scale: 1, ease: 'none',
      scrollTrigger: { trigger: '.hero-shot', start: 'top 95%', end: 'top 25%', scrub: true }
    });

    // Textos e cartões
    gsap.utils.toArray('section:not(.hero) .reveal').forEach(el => {
      gsap.from(el, { y: 30, opacity: 0, duration: 1, ease: 'expo.out', scrollTrigger: { trigger: el, start: 'top 88%' } });
    });
    ScrollTrigger.batch('.card-in', {
      start: 'top 90%',
      onEnter: els => gsap.from(els, { y: 50, opacity: 0, scale: 0.96, stagger: 0.09, duration: 1, ease: 'expo.out', overwrite: true })
    });

    // Recursos: texto entra de lado, print com leve paralaxe
    gsap.utils.toArray('.feature').forEach(f => {
      const rev = f.classList.contains('reverse');
      gsap.from(f.querySelector('.feature-text'), { x: rev ? 60 : -60, opacity: 0, duration: 1.2, ease: 'expo.out', scrollTrigger: { trigger: f, start: 'top 78%' } });
      gsap.from(f.querySelector('.feature-shot'), { x: rev ? -80 : 80, opacity: 0, rotateY: rev ? 8 : -8, duration: 1.4, ease: 'expo.out', scrollTrigger: { trigger: f, start: 'top 78%' } });
      gsap.to(f.querySelector('.feature-shot img'), { yPercent: -4, scale: 1.06, ease: 'none', scrollTrigger: { trigger: f, start: 'top bottom', end: 'bottom top', scrub: true } });
    });

    // Modo Lotus: no PC a galeria anda para o lado enquanto a página rola
    const mm = gsap.matchMedia();
    mm.add('(min-width: 901px)', () => {
      const rail = document.querySelector('.rail');
      const dist = () => rail.scrollWidth - window.innerWidth;
      gsap.to(rail, {
        x: () => -dist(), ease: 'none',
        scrollTrigger: { trigger: '.console-pin', start: 'top top', end: () => '+=' + dist(), pin: true, scrub: 0.6, invalidateOnRefresh: true, anticipatePin: 1 }
      });
    });

    // Chamada final: flor gira suave ao entrar
    gsap.from('.final-flower', { scale: 0.4, rotate: -90, opacity: 0, duration: 1.6, ease: 'expo.out', scrollTrigger: { trigger: '.final', start: 'top 80%' } });
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', animate);
  else animate();
})();
