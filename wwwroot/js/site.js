'use strict';
const menu = document.querySelector('.menu-toggle');
menu?.addEventListener('click', () => {
    const nav = document.querySelector('.nav');
    const open = nav.classList.toggle('open');
    menu.setAttribute('aria-expanded', String(open));
});
document.querySelectorAll('form[data-confirm]').forEach(form => form.addEventListener('submit', e => {
    if (!window.confirm(form.dataset.confirm))e.preventDefault();
}
));
const slides = [ {
    image: 'forest-hero.png', label: 'ПРОСТЫЕ РАДОСТИ В ЛЮБОЕ ВРЕМЯ ГОДА'
}, {
    image: 'lake-house-wide.png', label: 'ПРОГУЛКИ У ВОДЫ И ТИХИЕ ВЕЧЕРА'
}, {
    image: 'family-house-wide.png', label: 'УЮТНЫЕ ДОМИКИ СРЕДИ ЛЕСА'
}
];
let slide = 0;
function showSlide(delta) {
    slide = (slide + delta + slides.length)%slides.length;
    const item = slides[slide];
    document.querySelector('.hero-image').src = '/images/' + item.image;
    document.querySelector('.hero-image').alt = ['Домик у озера в туманном лесу', 'Деревянный дом с террасой у воды', 'Семейный дом на берегу озера'][slide];
    document.querySelector('#slide-label').textContent = '0' + (slide + 1) + ' / 03';
    document.querySelector('.hero-caption').textContent = item.label;
}
document.querySelector('#prev-slide')?.addEventListener('click', () => showSlide( - 1));
document.querySelector('#next-slide')?.addEventListener('click', () => showSlide(1));
const booking = document.querySelector('#booking-form');
if (booking) {
    const service = document.querySelector('#service-select'), date = document.querySelector('#booking-date'), hour = document.querySelector('#booking-hour'), duration = document.querySelector('#booking-duration'), guests = document.querySelector('#booking-guests');
    const checks = [...booking.querySelectorAll('input[name="extras"]')];
    const money = n => new Intl.NumberFormat('ru-RU', {
        maximumFractionDigits: 0
    }
    ).format(n) + ' ₽';
    const key = 'gushcha-booking';
    if (!location.search) {
        try {
            const saved = JSON.parse(sessionStorage.getItem(key) || 'null');
            if (saved) {
                if ([...service.options].some(x => x.value === saved.service))service.value = saved.service;
                if (saved.date >= date.min)date.value = saved.date;
                hour.value = saved.hour;
                duration.value = saved.duration;
                guests.value = saved.guests;
                checks.forEach(x => x.checked = saved.extras.includes(x.value));
            }
        }
        catch {
        }
    }
    let requestId = 0;
    async function availability() {
        const current = ++requestId;
        const box = document.querySelector('#availability');
        box.textContent = 'Проверяем занятость…';
        try {
            const res = await fetch('/Availability?' + new URLSearchParams( {
                serviceId: service.value, date: date.value
            }
            ));
            if (!res.ok)throw Error();
            const slots = await res.json();
            if (current !== requestId)return;
            box.textContent = slots.length ? 'Занято: ' + slots.map(x => x.start + '–' + x.end).join(', ') + '. Выберите свободный интервал.': 'На эту дату объект свободен. Доступность дополнений проверим при отправке.';
        }
        catch {
            if (current === requestId)box.textContent = 'Не удалось проверить занятость. Повторная проверка будет при отправке заявки.';
        }
    }
    function calculate() {
        const selected = service.selectedOptions[0];
        if (!selected) {
            document.querySelector('#total-price').textContent = 'Нет доступных мест';
            return;
        }
        const cap = Number(selected.dataset.capacity);
        guests.max = cap;
        if (Number(guests.value)>cap)guests.value = cap;
        const maxHours = 22 - Number(hour.value);
        [...duration.options].forEach(x => x.disabled = Number(x.value)>maxHours);
        if (Number(duration.value)>maxHours)duration.value = maxHours;
        const hours = Number(duration.value), count = Number(guests.value) || 1;
        const base = Number(selected.dataset.price) * hours;
        const extra = checks.filter(x => x.checked).reduce((total, x) => total + Number(x.dataset.price) * (x.dataset.unit === 'hour' ? hours: x.dataset.unit === 'guest' ? count: 1), 0);
        document.querySelector('#summary-name').textContent = selected.textContent.split(' · ')[0];
        document.querySelector('#base-price').textContent = money(base);
        document.querySelector('#extras-price').textContent = money(extra);
        document.querySelector('#total-price').textContent = money(base + extra);
        try {
            sessionStorage.setItem(key, JSON.stringify( {
                service: service.value, date: date.value, hour: hour.value, duration: duration.value, guests: guests.value, extras: checks.filter(x => x.checked).map(x => x.value)
            }
            ));
        }
        catch {
        }
    }
    booking.addEventListener('input', calculate);
    service.addEventListener('change', availability);
    date.addEventListener('change', availability);
    calculate();
    availability();
    booking.addEventListener('submit', () => {
        const button = booking.querySelector('button[type="submit"],button:not([type])');
        if (button) {
            button.disabled = true;
            button.textContent = 'Отправляем заявку…';
        }
    });
}
