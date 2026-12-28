/*
 * Missing Episodes Counter: the part in the web interface.
 *
 * Seasons and series with unwatched missing episodes get a badge of their own: the number of all
 * unwatched episodes, orange when some of them are there, red when none is. Those that have an
 * episode in more than one file get one as well, in Jellyfin's blue, because Jellyfin counts the
 * files. Everywhere else Jellyfin's badge stays, only that it shows the number instead of "99+".
 *
 * Users who do not display missing episodes only get the second of these: an episode counts once
 * for everybody.
 *
 * Nothing of Jellyfin's is removed or rebuilt, only hidden by a style. Some pages are drawn by
 * React, which fails when an element it made is gone. If this script stops working, the page looks
 * as it does without the plugin.
 */
(function () {
    'use strict';

    const TILES = ['Series', 'Season']
        .flatMap(type => [`.card[data-id][data-type="${type}"]`, `.listItem[data-id][data-type="${type}"]`])
        .join(',');

    const STATE = 'data-missing-episodes';  // on a tile: "pending" or "counted"
    const BADGE = 'missingEpisodesBadge';

    const IDS_PER_REQUEST = 100;        // 33 characters each; the server refuses request lines over 8 KB
    const MAX_AGE_MS = 60 * 1000;       // live messages normally renew the counts, this is for when none arrive
    const RETRY_MS = 15 * 1000;         // after a failed request
    const PENDING_MS = 1500;            // a badge is never held back longer than this
    const MESSAGE_DELAY_MS = 150;       // live messages come in bursts

    const TEXTS = {
        en: (available, missing) => `${available} available, ${missing} missing`,
        de: (available, missing) => `${available} da, ${missing} fehlen`
    };

    const CHECK_MARK = '<svg class="indicatorIcon" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true">'
        + '<path d="M9 16.17 4.83 12l-1.42 1.41L9 19 21 7l-1.41-1.41z"/></svg>';

    const STYLES = `
        [${STATE}="pending"] :is(.countIndicator, .playedIndicator):not(.${BADGE}) { visibility: hidden; }
        [${STATE}="counted"] :is(.countIndicator, .playedIndicator):not(.${BADGE}) { display: none !important; }
        .${BADGE} {
            box-sizing: border-box;
            width: auto;
            min-width: 2em;
            margin: 0 !important;
            padding: 0 0.3em;
            font-size: 88%;
            box-shadow: 0 2px 2px 0 rgba(0, 0, 0, 0.14), 0 1px 5px 0 rgba(0, 0, 0, 0.12), 0 3px 1px -2px rgba(0, 0, 0, 0.2);
        }
        .${BADGE}-some { background: #c65d00; color: #fff; }
        .${BADGE}-all { background: #c33; color: #fff; }
        .${BADGE}-watched { padding: 0; font-size: 80%; }
        .${BADGE} svg { width: 1.6em; height: 1.6em; font-size: 1em; }
    `;

    /** @type {Map<string, {available: number, missing: number, extraFiles: number, time: number, round: number}>} */
    const counts = new Map();
    const wanted = new Set();
    const requested = new Set();

    let client = null;       // the ApiClient the counts belong to
    let userId = null;
    let unsubscribe = null;
    let round = 0;           // goes up with every live message; counts from earlier rounds are asked for again
    let askAgainAt = 0;
    let showsMissing = false; // whether the user displays missing episodes
    let timer = 0;

    function enabledKey() {
        return `missingEpisodesCounter-enabled-${userId}`;
    }

    /** Whether this user is known to display missing episodes. Only then is a badge held back. */
    function isKnownEnabled() {
        try {
            return localStorage.getItem(enabledKey()) === '1';
        } catch {
            return false;
        }
    }

    function rememberEnabled(enabled) {
        try {
            if (enabled) {
                localStorage.setItem(enabledKey(), '1');
            } else {
                localStorage.removeItem(enabledKey());
            }
        } catch {
            // No storage: the numbers of the first page change visibly, nothing else.
        }
    }

    /** Follows whoever is signed in. Returns whether anybody is. */
    function connect() {
        const current = window.ApiClient;
        const currentUserId = current?.getCurrentUserId?.();
        if (!currentUserId || !current.accessToken()) {
            return false;
        }

        if (current !== client || currentUserId !== userId) {
            unsubscribe?.();
            client = current;
            userId = currentUserId;
            counts.clear();
            wanted.clear();
            requested.clear();
            askAgainAt = 0;
            unsubscribe = client.subscribe?.(['UserDataChanged', 'LibraryChanged'], onLiveMessage) ?? null;
        }

        return true;
    }

    function onLiveMessage() {
        round++;
        update(document.querySelectorAll(TILES), MESSAGE_DELAY_MS);
    }

    function isCurrent(count) {
        return count.round === round && Date.now() - count.time < MAX_AGE_MS;
    }

    function badgeText(available, missing) {
        const language = (document.documentElement.lang || 'en').slice(0, 2).toLowerCase();
        return (TEXTS[language] ?? TEXTS.en)(available, missing);
    }

    /** Where the badge goes: Jellyfin's own place for it, or the same element Jellyfin would make. */
    function badgePlace(tile) {
        const isCard = tile.classList.contains('card');
        const name = isCard ? 'cardIndicators' : 'listItemIndicators';
        const place = tile.querySelector(`.${name}`);
        if (place) {
            return place;
        }

        const image = tile.querySelector(isCard ? '.cardImageContainer' : '.listItemImage');
        if (!image) {
            return null;
        }

        const created = document.createElement('div');
        created.className = isCard ? name : `indicators ${name}`;
        image.appendChild(created);
        return created;
    }

    function setState(tile, state) {
        if (state === null) {
            tile.removeAttribute(STATE);
        } else if (tile.getAttribute(STATE) !== state) {
            tile.setAttribute(STATE, state);
        }
    }

    function setText(element, text) {
        if (element.textContent !== text) {
            element.textContent = text;
        }
    }

    /**
     * Fills the badge. Without a missing episode it looks like Jellyfin's own. Every theme colors
     * fullSyncIndicator the same as countIndicator and playedIndicator, and those two names have to
     * stay Jellyfin's: it looks for them on the tile when a live message arrives, and writes into
     * what it finds.
     */
    function fill(badge, { available, missing }) {
        const unwatched = available + missing;
        const kinds = missing > 0
            ? [`${BADGE}-${available > 0 ? 'some' : 'all'}`]
            : ['fullSyncIndicator', ...(unwatched > 0 ? [] : [`${BADGE}-watched`])];

        badge.className = ['indicator', BADGE, ...kinds].join(' ');
        badge.title = missing > 0 ? badgeText(available, missing) : '';
        if (unwatched > 0) {
            setText(badge, String(unwatched));
        } else if (!badge.querySelector('svg')) {
            badge.innerHTML = CHECK_MARK;
        }
    }

    function draw(tile) {
        const badge = tile.querySelector(`.${BADGE}`);
        const count = counts.get(tile.dataset.id);

        if (!count) {
            badge?.remove();
            setState(tile, isKnownEnabled() && Date.now() >= askAgainAt ? 'pending' : null);
            return;
        }

        if (count.missing === 0 && count.extraFiles === 0) {
            badge?.remove();
            setState(tile, null);
            const own = tile.querySelector('.countIndicator:not(.childCountIndicator)');
            if (own && showsMissing && count.available >= 100) {
                setText(own, String(count.available));
            }

            return;
        }

        const target = badge ?? document.createElement('div');
        if (!badge) {
            const place = badgePlace(tile);
            if (!place) {
                return;
            }

            place.appendChild(target);
        }

        fill(target, count);
        setState(tile, 'counted');
    }

    /** Whether a tile belongs to the server the counts come from. Ids of another one mean nothing here. */
    function isOwn(tile) {
        return !tile.dataset.serverid || tile.dataset.serverid === client.serverId();
    }

    function update(tiles, delay = 0) {
        if (!connect()) {
            return;
        }

        for (const tile of [...tiles].filter(isOwn)) {
            draw(tile);

            const count = counts.get(tile.dataset.id);
            if (!count || !isCurrent(count)) {
                wanted.add(tile.dataset.id);
            }
        }

        // What was just drawn needs no second look.
        observer.takeRecords();

        if (wanted.size && !timer) {
            timer = setTimeout(request, Math.max(delay, askAgainAt - Date.now()));
        }
    }

    function redraw(ids) {
        for (const tile of document.querySelectorAll(TILES)) {
            if (ids.has(tile.dataset.id) && isOwn(tile)) {
                draw(tile);
            }
        }

        observer.takeRecords();
    }

    function release(ids) {
        for (const tile of document.querySelectorAll(`[${STATE}="pending"]`)) {
            if (ids.has(tile.dataset.id)) {
                setState(tile, null);
            }
        }
    }

    function request() {
        timer = 0;
        if (!connect()) {
            wanted.clear();
            return;
        }

        const ids = [...wanted].filter(id => !requested.has(id));
        wanted.clear();
        for (let start = 0; start < ids.length; start += IDS_PER_REQUEST) {
            requestCounts(new Set(ids.slice(start, start + IDS_PER_REQUEST)));
        }
    }

    async function requestCounts(ids) {
        const askedClient = client;
        const askedUserId = userId;
        const askedRound = round;

        ids.forEach(id => requested.add(id));
        const patience = setTimeout(() => release(ids), PENDING_MS);

        let answer = null;
        try {
            answer = await askedClient.getJSON(askedClient.getUrl('MissingEpisodesCounter/Counts', { ids: [...ids].join(',') }));
        } catch (error) {
            console.warn('[Missing Episodes Counter] No counts, the numbers stay as they are.', error);
        }

        clearTimeout(patience);

        // Somebody else has signed in meanwhile.
        if (askedClient !== client || askedUserId !== userId) {
            return;
        }

        ids.forEach(id => requested.delete(id));

        if (!answer) {
            askAgainAt = Date.now() + RETRY_MS;
            release(ids);
            redraw(ids);
            return;
        }

        showsMissing = answer.Enabled;
        rememberEnabled(showsMissing);
        for (const { Id, Available, Missing, ExtraFiles } of answer.Tiles) {
            counts.set(Id, { available: Available, missing: Missing, extraFiles: ExtraFiles, time: Date.now(), round: askedRound });
        }

        redraw(ids);
        release(ids);

        // A live message came in while the request was under way.
        if (askedRound !== round) {
            update(document.querySelectorAll(TILES));
        }
    }

    const observer = new MutationObserver(records => {
        const tiles = new Set();
        for (const { target, addedNodes } of records) {
            const element = target.nodeType === Node.ELEMENT_NODE ? target : target.parentElement;
            const tile = element?.closest(TILES);
            if (tile) {
                tiles.add(tile);
            }

            for (const node of addedNodes) {
                if (node.nodeType === Node.ELEMENT_NODE) {
                    if (node.matches(TILES)) {
                        tiles.add(node);
                    }

                    node.querySelectorAll(TILES).forEach(found => tiles.add(found));
                }
            }
        }

        if (tiles.size) {
            update(tiles);
        }
    });

    const styles = document.createElement('style');
    styles.textContent = STYLES;
    document.head.appendChild(styles);

    observer.observe(document.body, {
        subtree: true,
        childList: true,
        characterData: true,
        attributes: true,
        attributeFilter: ['data-id']
    });

    update(document.querySelectorAll(TILES));
})();
