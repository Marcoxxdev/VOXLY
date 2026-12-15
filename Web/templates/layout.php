<?php
/** @var string $content */
$nav = [
    ['dashboard', 'dashboard', 'nav.dashboard'],
    ['clients',   'users',     'nav.clients'],
    ['channels',  'channel',   'nav.channels'],
    ['ranks',     'shield',    'nav.ranks'],
    ['bans',      'ban',       'nav.bans'],
    ['logs',      'file',      'nav.logs'],
    ['settings',  'settings',  'nav.settings'],
];
?>
<!doctype html>
<html lang="<?= e($lang) ?>">
<head>
    <meta charset="utf-8">
    <meta name="viewport" content="width=device-width, initial-scale=1">
    <meta name="color-scheme" content="dark">
    <title><?= e($title) ?> · Voxly</title>
    <link rel="icon" href="<?= e(asset('favicon.svg')) ?>" type="image/svg+xml">
    <link rel="stylesheet" href="<?= e(asset('css/app.css')) ?>">
</head>
<body>
<div class="app">
    <aside class="sidebar" id="sidebar">
        <a class="brand" href="<?= e(url('dashboard')) ?>">
            <img src="assets/favicon.svg" alt="" width="36" height="36">
            <div><strong>Voxly</strong><span>Web</span></div>
        </a>
        <nav class="nav" aria-label="Menu">
            <?php if ($switchServers !== []): ?>
                <span class="nav-title"><?= e(t('nav.server')) ?></span>
                <?php foreach ($nav as [$r, $ic, $label]): ?>
                    <a class="<?= $route === $r ? 'active' : '' ?>" href="<?= e(url($r)) ?>"><?= icon($ic) ?> <?= e(t($label)) ?></a>
                <?php endforeach; ?>
            <?php endif; ?>
            <span class="nav-title"><?= e(t('nav.panel')) ?></span>
            <a class="<?= $route === 'servers' ? 'active' : '' ?>" href="<?= e(url('servers')) ?>"><?= icon('server') ?> <?= e(t('nav.servers')) ?></a>
            <a class="<?= $route === 'account' ? 'active' : '' ?>" href="<?= e(url('account')) ?>"><?= icon('lock') ?> <?= e(t('nav.account')) ?></a>
        </nav>
        <div class="sidebar-foot">
            <span class="muted small"><?= icon('server', 14) ?> <?= e($alias !== '' ? $alias : t('srv.none')) ?></span>
        </div>
    </aside>
    <div class="main">
        <header class="topbar">
            <button class="btn btn-icon btn-ghost menu-btn" type="button" data-toggle-sidebar aria-label="Menu"><?= icon('menu') ?></button>
            <div class="topbar-title">
                <h1><?= e($title) ?></h1>
                <span class="muted small"><?= e($alias) ?></span>
            </div>
            <?php if (count($switchServers) > 1): ?>
                <form method="post" action="<?= e(url('servers')) ?>" class="inline switcher">
                    <?= csrf_field() ?><input type="hidden" name="action" value="switch">
                    <select name="server" data-autosubmit aria-label="<?= e(t('srv.switch')) ?>">
                        <?php foreach ($switchServers as $sid => $sname): ?>
                            <option value="<?= e($sid) ?>" <?= $sid === $activeId ? 'selected' : '' ?>><?= e($sname) ?></option>
                        <?php endforeach; ?>
                    </select>
                </form>
            <?php endif; ?>
            <div class="topbar-actions">
                <span class="lang">
                    <?= icon('globe', 15) ?>
                    <?php foreach (\Voxly\Web\Support\I18n::LANGUAGES as $code => $label): ?>
                        <a class="<?= $code === $lang ? 'on' : '' ?>" href="index.php?<?= e(http_build_query(array_merge($_GET, ['lang' => $code]))) ?>"><?= e(strtoupper($code)) ?></a>
                    <?php endforeach; ?>
                </span>
                <form method="post" action="<?= e(url('login')) ?>" class="inline">
                    <?= csrf_field() ?>
                    <input type="hidden" name="action" value="logout">
                    <button class="btn btn-ghost" type="submit" title="<?= e(t('nav.logout')) ?>"><?= icon('logout', 16) ?> <span class="hide-sm"><?= e(t('nav.logout')) ?></span></button>
                </form>
            </div>
        </header>
        <main class="content">
            <?php foreach ($flash as $f): ?>
                <div class="toast <?= e($f['type']) ?>" role="status"><?= e($f['message']) ?></div>
            <?php endforeach; ?>
            <?= $content ?>
        </main>
        <footer class="footer">
            <span><?= e(t('footer.credit')) ?></span>
            <span class="muted">Voxly Web v<?= e(\Voxly\Web\App::VERSION) ?> · PHP <?= e(PHP_MAJOR_VERSION . '.' . PHP_MINOR_VERSION) ?></span>
        </footer>
    </div>
</div>
<script src="<?= e(asset('js/app.js')) ?>" defer></script>
</body>
</html>
