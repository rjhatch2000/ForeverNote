// The charts of the Reports page: one line each, because the numbers of notes and of accounts don't fit on the same scale.
// The table on the page has the same numbers.
(function () {
    var DAY = 24 * 60 * 60 * 1000;
    // The days are in UTC
    var longDate = new Intl.DateTimeFormat(undefined, { year: 'numeric', month: 'short', day: 'numeric', timeZone: 'UTC' });
    var shortDate = new Intl.DateTimeFormat(undefined, { month: 'short', day: 'numeric', timeZone: 'UTC' });
    var monthDate = new Intl.DateTimeFormat(undefined, { year: 'numeric', month: 'short', timeZone: 'UTC' });
    var number = new Intl.NumberFormat('en-US');
    var compact = new Intl.NumberFormat('en-US', { notation: 'compact', maximumFractionDigits: 1 });

    document.querySelectorAll('time[data-day]').forEach(function (element) {
        element.textContent = longDate.format(Date.parse(element.dataset.day));
    });

    var json = document.getElementById('report-data');
    if (!json)
        return;
    var data = JSON.parse(json.textContent);
    var times = data.days.map(function (day) { return Date.parse(day); });

    function add(parent, name, attributes, text) {
        var element = document.createElementNS('http://www.w3.org/2000/svg', name);
        for (var key in attributes)
            element.setAttribute(key, attributes[key]);
        if (text !== undefined)
            element.textContent = text;
        parent.appendChild(element);
        return element;
    }

    // 1, 2 or 5 with zeros, so there are at most 4 steps. Things can't be counted in halves.
    function getStep(max) {
        var power = Math.pow(10, Math.floor(Math.log10(Math.max(1, max / 4))));
        return [1, 2, 5, 10].map(function (x) { return x * power; }).find(function (x) { return x * 4 >= max; });
    }

    function draw(chart) {
        var values = data.values[chart.dataset.chart];
        var last = values.length - 1;
        var width = chart.clientWidth;
        var height = chart.clientHeight;
        if (width < 100)
            return;

        var step = getStep(Math.max.apply(null, values));
        var top = Math.max(1, Math.ceil(Math.max.apply(null, values) / step)) * step;
        var format = top >= 10000 ? compact : number;
        var left = format.format(top).length * 7 + 10;
        var plot = { left: left, right: width - 8, top: 8, bottom: height - 24 };
        function x(index) { return plot.left + (times[index] - times[0]) / (times[last] - times[0]) * (plot.right - plot.left); }
        function y(value) { return plot.bottom - value / top * (plot.bottom - plot.top); }

        chart.textContent = '';
        var svg = add(chart, 'svg', {
            role: 'img', tabindex: 0,
            'aria-label': chart.dataset.name + ': from ' + number.format(values[0]) + ' on ' + longDate.format(times[0]) + ' to ' + number.format(values[last]) + ' on ' + longDate.format(times[last])
                + '. The arrow keys show each day.',
        });
        for (var value = 0; value <= top; value += step) {
            add(svg, 'line', { class: 'report-grid', x1: plot.left, x2: plot.right, y1: y(value), y2: y(value) });
            add(svg, 'text', { x: plot.left - 8, y: y(value) + 4, 'text-anchor': 'end' }, format.format(value));
        }
        var dates = times[last] - times[0] > 300 * DAY ? monthDate : shortDate;
        add(svg, 'text', { x: plot.left, y: height - 4 }, dates.format(times[0]));
        add(svg, 'text', { x: plot.right, y: height - 4, 'text-anchor': 'end' }, dates.format(times[last]));

        var points = values.map(function (value, index) { return x(index).toFixed(1) + ',' + y(value).toFixed(1); }).join(' ');
        add(svg, 'polygon', { class: 'report-area', points: plot.left + ',' + plot.bottom + ' ' + points + ' ' + plot.right + ',' + plot.bottom });
        add(svg, 'polyline', { class: 'report-line', points: points });
        var crosshair = add(svg, 'line', { class: 'report-crosshair', y1: plot.top, y2: plot.bottom, visibility: 'hidden' });
        var dot = add(svg, 'circle', { class: 'report-dot', r: 5 });

        var tip = document.createElement('div');
        tip.className = 'report-tip';
        tip.setAttribute('aria-live', 'polite');
        tip.hidden = true;
        var tipValue = tip.appendChild(document.createElement('strong'));
        var tipDay = tip.appendChild(document.createElement('span'));
        chart.appendChild(tip);

        var current = last;
        function show(index) {
            current = index;
            dot.setAttribute('cx', x(index));
            dot.setAttribute('cy', y(values[index]));
            crosshair.setAttribute('x1', x(index));
            crosshair.setAttribute('x2', x(index));
            crosshair.setAttribute('visibility', 'visible');
            tipValue.textContent = number.format(values[index]) + ' ' + chart.dataset.name.toLowerCase();
            tipDay.textContent = longDate.format(times[index]);
            tip.hidden = false;
            // On the side with room, so it doesn't cover the point
            var isRight = x(index) + 12 + tip.offsetWidth <= width;
            tip.style.left = (isRight ? x(index) + 12 : Math.max(0, x(index) - 12 - tip.offsetWidth)) + 'px';
        }
        function hide() {
            show(last);
            crosshair.setAttribute('visibility', 'hidden');
            tip.hidden = true;
        }
        hide();

        function follow(event) {
            var position = event.clientX - svg.getBoundingClientRect().left;
            var nearest = 0;
            for (var i = 1; i <= last; i++)
                if (Math.abs(x(i) - position) < Math.abs(x(nearest) - position))
                    nearest = i;
            show(nearest);
        }
        svg.addEventListener('pointermove', follow);
        svg.addEventListener('pointerdown', follow);
        svg.addEventListener('pointerleave', hide);
        svg.addEventListener('blur', hide);
        svg.addEventListener('focus', function () { if (svg.matches(':focus-visible')) show(last); });
        svg.addEventListener('keydown', function (event) {
            var index = { ArrowLeft: Math.max(0, current - 1), ArrowRight: Math.min(last, current + 1), Home: 0, End: last }[event.key];
            if (index === undefined)
                return;
            event.preventDefault();
            show(index);
        });
    }

    var observer = new ResizeObserver(function (entries) {
        entries.forEach(function (entry) { draw(entry.target); });
    });
    document.querySelectorAll('.report-chart').forEach(function (chart) { observer.observe(chart); });
})();
