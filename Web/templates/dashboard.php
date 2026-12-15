<?php
$online = (int) ($status['online'] ?? 0);
$max = max(1, (int) ($status['max'] ?? 1));
?>
<section class="stats">
    <div class="stat"><span class="stat-label"><?= e(t('dash.online')) ?></span><strong><?= $online ?> / <?= $max ?></strong><meter min="0" max="<?= $max ?>" value="<?= $online ?>"></meter></div>
    <div class="stat"><span class="stat-label"><?= e(t('nav.channels')) ?></span><strong><?= (int) ($status['channels'] ?? 0) ?></strong><small><?= e(t('dash.title')) ?>: <?= e(v($status, 'title') !== '' ? v($status, 'title') : '—') ?></small></div>
    <div class="stat"><span class="stat-label"><?= e(t('dash.ranks')) ?></span><strong><?= (int) ($status['ranks'] ?? 0) ?></strong><small><?= e(t('dash.ranks_hint')) ?></small></div>
    <div class="stat"><span class="stat-label"><?= e(t('dash.uptime')) ?></span><strong><?= e(duration((int) ($status['uptime'] ?? 0))) ?></strong><small>Voxly v<?= e(v($status, 'version')) ?></small></div>
</section>
<section class="card">
    <div class="card-head">
        <h2><?= icon('channel', 18) ?> <?= e(t('dash.live')) ?></h2>
        <?php if ($refresh > 0): ?>
            <span class="muted small live"><span class="dot"></span> <?= e(t('dash.auto', $refresh)) ?></span>
        <?php endif; ?>
    </div>
    <div class="tree" id="tree" <?= $refresh > 0 ? 'data-refresh-url="' . e(url('dashboard', ['partial' => 'tree'])) . '" data-refresh-seconds="' . (int) $refresh . '"' : '' ?>>
        <?php \Voxly\Web\Support\View::render('tree', ['rows' => $rows, 'ranks' => $ranks], ''); ?>
    </div>
</section>
