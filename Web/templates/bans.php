<?php $act = e(url('bans')); ?>
<section class="card">
    <div class="card-head">
        <h2><?= icon('ban', 18) ?> <?= e(t('nav.bans')) ?> <span class="badge"><?= count($banned) ?></span></h2>
        <label class="search"><?= icon('search', 15) ?><input type="search" data-filter="#bans" placeholder="<?= e(t('act.search')) ?>"></label>
    </div>
    <div class="table-wrap">
        <table class="table" id="bans">
            <thead><tr><th><?= e(t('col.nick')) ?></th><th><?= e(t('col.rank')) ?></th><th class="hide-sm"><?= e(t('col.last_seen')) ?></th><th class="hide-sm"><?= e(t('col.first_seen')) ?></th><th class="right"><?= e(t('col.actions')) ?></th></tr></thead>
            <tbody>
            <?php foreach ($banned as $c): $cid = (int) $c['id']; ?>
                <tr>
                    <td><strong><?= e($c['nick']) ?></strong></td>
                    <td><?= rank_badge((int) ($c['rank'] ?? 0), $ranks) ?></td>
                    <td class="nowrap hide-sm"><?= e(dt((int) ($c['lastSeen'] ?? 0))) ?></td>
                    <td class="nowrap hide-sm"><?= e(dt((int) ($c['firstSeen'] ?? 0))) ?></td>
                    <td class="right actions">
                        <form method="post" action="<?= $act ?>" class="inline">
                            <?= csrf_field() ?><input type="hidden" name="action" value="unban"><input type="hidden" name="cid" value="<?= $cid ?>">
                            <button class="btn btn-sm"><?= e(t('act.unban')) ?></button>
                        </form>
                        <form method="post" action="<?= $act ?>" class="inline" data-confirm="<?= e(t('confirm.forget', $c['nick'])) ?>">
                            <?= csrf_field() ?><input type="hidden" name="action" value="forget"><input type="hidden" name="cid" value="<?= $cid ?>">
                            <button class="btn btn-sm btn-icon btn-danger" title="<?= e(t('act.forget')) ?>" <?= !empty($c['online']) ? 'disabled' : '' ?>><?= icon('trash', 15) ?></button>
                        </form>
                    </td>
                </tr>
            <?php endforeach; ?>
            <?php if ($banned === []): ?><tr><td colspan="5" class="empty"><?= e(t('empty.bans')) ?></td></tr><?php endif; ?>
            </tbody>
        </table>
    </div>
</section>
