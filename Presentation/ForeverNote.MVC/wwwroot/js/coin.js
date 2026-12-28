// Flips the coin and rolls the dice
(function () {
    var DURATION = 500;
    var STORAGE_KEY = 'dice';
    var coin = document.getElementById('coin');
    var coinResult = document.getElementById('coin-result');
    var dice = document.getElementById('dice');
    var diceResult = document.getElementById('dice-result');
    var count = document.getElementById('dice-count');
    var sides = document.getElementById('dice-sides');

    // From 0 to max - 1, all with the same chance
    function getRandom(max) {
        var values = new Uint32Array(1);
        // The numbers above the last multiple would give the lower ones a bit more chance
        var limit = Math.floor(0x100000000 / max) * max;
        do {
            crypto.getRandomValues(values);
        } while (values[0] >= limit);
        return values[0] % max;
    }

    // Doesn't start again while it moves
    function move(element, onDone) {
        if (element.classList.contains('is-moving'))
            return;
        element.classList.add('is-moving');
        setTimeout(function () {
            element.classList.remove('is-moving');
            onDone();
        }, DURATION);
    }

    // The same text twice wouldn't be read aloud, so it is emptied first
    document.getElementById('coin-flip').addEventListener('click', function () {
        move(coin, function () {
            var isTails = getRandom(2) === 1;
            coin.classList.toggle('is-tails', isTails);
            coin.textContent = coinResult.textContent = isTails ? 'Tails' : 'Heads';
        });
        coinResult.textContent = '\u2026';
    });

    function showDice(values) {
        dice.replaceChildren.apply(dice, values.map(function (value) {
            var die = document.createElement('span');
            die.className = 'die';
            die.textContent = value;
            return die;
        }));
    }

    document.getElementById('dice-form').addEventListener('submit', function (event) {
        event.preventDefault();
        var number = Number(count.value);
        var max = Number(sides.value);
        move(dice, function () {
            var values = Array.from({ length: number }, function () { return getRandom(max) + 1; });
            showDice(values);
            var total = values.reduce(function (sum, value) { return sum + value; }, 0);
            diceResult.textContent = number === 1 ? String(total) : values.join(' + ') + ' = ' + total;
        });
        diceResult.textContent = '\u2026';
        try {
            localStorage.setItem(STORAGE_KEY, JSON.stringify({ count: number, sides: max }));
        } catch {
            // Then it starts with one die the next time
        }
    });

    function showQuestions() {
        showDice(Array(Math.min(Math.max(Math.floor(Number(count.value)) || 1, 1), 10)).fill('?'));
    }

    count.addEventListener('input', function () {
        if (dice.classList.contains('is-moving'))
            return;
        showQuestions();
        diceResult.textContent = 'What will it be?';
    });

    // The dice of the last time
    try {
        var last = JSON.parse(localStorage.getItem(STORAGE_KEY));
        if (last && last.count >= 1 && last.count <= 10 && Array.from(sides.options).some(function (option) { return option.value === String(last.sides); })) {
            count.value = last.count;
            sides.value = last.sides;
        }
    } catch {
        // One die of six sides
    }
    showQuestions();
})();
