// Small touches on top of server-rendered pages. Every page works without this file.
const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;

// ---- Current page in the menu
const here = location.pathname.replace(/\/$/, '') || '/';
const menu = [...document.querySelectorAll('.main-nav a')].filter((a) => a.pathname !== '/');
const current = menu.filter((a) => here === a.pathname || here.startsWith(a.pathname + '/')).sort((a, b) => b.pathname.length - a.pathname.length)[0]
  ?? menu.find((a) => (a.pathname === '/shop/cart' && here.startsWith('/shop/checkout')) || (a.pathname === '/customer' && /^\/shop\/(cards|addresses)$/.test(here)));
current?.setAttribute('aria-current', 'page');

// ---- "Are you sure?" dialog for actions that can't be undone
document.addEventListener('submit', (event) => {
  const form = event.target;
  if (!form.dataset.confirm) {
    // Stop double submits while the next page loads.
    if (form.method === 'post') setTimeout(() => form.querySelectorAll('button').forEach((b) => { b.disabled = true; }));
    return;
  }
  event.preventDefault();
  const label = form.querySelector('button[type=submit]').textContent;
  const dialog = document.createElement('dialog');
  dialog.className = 'confirm';
  const text = document.createElement('p');
  text.textContent = form.dataset.confirm;
  const actions = document.createElement('div');
  actions.className = 'actions';
  const yes = document.createElement('button');
  yes.textContent = label;
  yes.className = 'danger';
  yes.addEventListener('click', () => { yes.disabled = true; form.submit(); });
  const no = document.createElement('button');
  no.textContent = 'Go back';
  no.className = 'secondary';
  no.addEventListener('click', () => dialog.close());
  actions.append(no, yes);
  dialog.append(text, actions);
  dialog.addEventListener('close', () => dialog.remove());
  document.body.append(dialog);
  dialog.showModal();
});
// A page restored with the Back button keeps its disabled buttons, so turn them on again.
addEventListener('pageshow', (event) => { if (event.persisted) document.querySelectorAll('button:disabled').forEach((b) => { b.disabled = false; }); });

// ---- Quantity buttons
for (const input of document.querySelectorAll('[data-stepper]')) {
  const label = input.closest('label');
  const box = document.createElement('div');
  box.className = 'stepper';
  const step = (label, sign, change) => {
    const button = document.createElement('button');
    button.type = 'button';
    button.textContent = sign;
    button.setAttribute('aria-label', label);
    button.addEventListener('click', () => { if (change > 0) input.stepUp(); else input.stepDown(); refresh(); });
    return button;
  };
  const less = step('One less', '−', -1);
  const more = step('One more', '+', 1);
  const refresh = () => { less.disabled = Number(input.value) <= 1; more.disabled = Number(input.value) >= 10; };
  input.addEventListener('input', refresh);
  // The visible label goes away, so the field carries its own name.
  input.setAttribute('aria-label', 'Quantity');
  label.replaceWith(box);
  box.append(less, input, more);
  refresh();
}

// ---- Fields that only matter for one choice, for example cuisine for restaurants
function toggleField(field, on) {
  field.closest('label').hidden = !on;
  field.disabled = !on;
  field.required = on;
}
for (const field of document.querySelectorAll('[data-when]')) {
  const [name, value] = field.dataset.when.split('=');
  const source = field.form.elements[name];
  const update = () => toggleField(field, source.value === value);
  source.addEventListener('change', update);
  update();
}
const method = document.querySelector('form[action="/shop/checkout/review"] [name=method]');
if (method) {
  const update = () => toggleField(method.form.elements.card, method.value === 'Card');
  method.addEventListener('change', update);
  update();
}

// ---- The clicked shopfront grows into the shop's own page (browsers with view transitions)
for (const shop of document.querySelectorAll('a.shop')) {
  shop.addEventListener('click', () => { shop.querySelector('.front').style.viewTransitionName = 'front'; });
}

// ---- The receipt prints when it scrolls into view
const paper = document.querySelector('.paper');
if (paper && !calm) {
  paper.classList.add('waiting');
  new IntersectionObserver((entries, watch) => {
    if (!entries[0].isIntersecting) return;
    paper.classList.replace('waiting', 'printing');
    watch.disconnect();
  }, { threshold: 0.3 }).observe(paper.parentElement);
}

// ---- Front page map: one order, two riders, one door
const map = document.querySelector('.hero-map');
if (map) {
  const LOOP = 15000;
  const rides = [
    { rider: '#rider-a', route: '#route-a', parcel: '.parcel.yellow', leave: 900, arrive: 7600 },
    { rider: '#rider-b', route: '#route-b', parcel: '.parcel.green', leave: 3200, arrive: 9800 },
  ].map((ride) => {
    const route = map.querySelector(ride.route);
    return { ...ride, rider: map.querySelector(ride.rider), route, parcel: map.querySelector(ride.parcel), length: route.getTotalLength() };
  });
  const ease = (t) => (t < 0.5 ? 2 * t * t : 1 - (2 - 2 * t) ** 2 / 2);

  const draw = (time) => {
    for (const { rider, route, parcel, length, leave, arrive } of rides) {
      const done = ease(Math.min(1, Math.max(0, (time - leave) / (arrive - leave))));
      const at = route.getPointAtLength(done * length);
      const before = route.getPointAtLength(Math.max(0, done * length - 6));
      const after = route.getPointAtLength(Math.min(length, done * length + 6));
      if (Math.abs(after.x - before.x) > 1) rider.dataset.face = after.x < before.x ? 'left' : 'right';
      rider.setAttribute('transform', `translate(${at.x.toFixed(1)} ${at.y.toFixed(1)})`);
      route.style.strokeDashoffset = 1 - done;
      const text = done === 0 ? 'Picking up' : done === 1 ? 'Delivered' : done > 0.82 ? 'Almost there' : 'On the way';
      const label = rider.querySelector('text');
      if (label.textContent !== text) label.textContent = text;
      parcel.classList.toggle('here', done === 1);
    }
    map.classList.toggle('ending', time > LOOP - 600);
  };

  if (calm) draw(5200);
  else {
    const toggle = map.querySelector('.map-toggle');
    let time = 0;
    let last = 0;
    let paused = false;
    let visible = true;
    let frame = 0;
    const tick = (now) => {
      time = (time + Math.min(now - last, 50)) % LOOP;
      last = now;
      draw(time);
      frame = requestAnimationFrame(tick);
    };
    const sync = () => {
      cancelAnimationFrame(frame);
      if (paused || !visible) return;
      last = performance.now();
      frame = requestAnimationFrame(tick);
    };
    toggle.hidden = false;
    toggle.addEventListener('click', () => { paused = !paused; toggle.textContent = paused ? 'Play' : 'Pause'; sync(); });
    new IntersectionObserver(([entry]) => { visible = entry.isIntersecting; sync(); }).observe(map);
    draw(0);
  }
  map.classList.add('ready');
}
