<?php foreach ($rows as $r):
    $ch = $r['channel'];
?>
    <div class="tree-row ch d0">
        <?= swatch((string) ($ch['color'] ?? '')) ?>
        <span class="name"><?= e($ch['name']) ?></span>
        <?php if (!empty($ch['hasPassword'])): ?><?= icon('lock', 13) ?><?php endif; ?>
        <?php if (!empty($ch['isLobby'])): ?><span class="badge accent"><?= e(t('chan.lobby')) ?></span><?php endif; ?>
        <?php if ($r['users']): ?><span class="count"><?= count($r['users']) ?></span><?php endif; ?>
    </div>
    <?php foreach ($r['users'] as $u): ?>
        <div class="tree-row cl d1">
            <?= icon('user', 14) ?>
            <span class="name"><?= e($u['nick']) ?></span>
            <?php if ((int) ($u['rank'] ?? 0) > 0): ?><?= rank_badge((int) $u['rank'], $ranks) ?><?php endif; ?>
            <?php if (!empty($u['afk'])): ?><span class="ico" title="AFK"><?= icon('moon', 13) ?></span><?php endif; ?>
            <?php if (v($u, 'game') !== ''): ?><span class="muted small"><?= e(v($u, 'game')) ?></span><?php endif; ?>
        </div>
    <?php endforeach; ?>
<?php endforeach; ?>
<?php if ($rows === []): ?><p class="empty"><?= e(t('empty.channels')) ?></p><?php endif; ?>
