<section class="card">
    <div class="card-head">
        <h2><?= icon('file', 18) ?> <?= e(t('nav.logs')) ?></h2>
        <div class="row gap">
            <select data-level-target="#logs" aria-label="<?= e(t('log.event')) ?>">
                <option value=""><?= e(t('log.all')) ?></option>
                <?php foreach ([1, 2, 3, 4] as $k): ?><option value="<?= $k ?>"><?= e(t('lg.' . $k)) ?></option><?php endforeach; ?>
            </select>
            <label class="search"><?= icon('search', 15) ?><input type="search" data-filter="#logs" placeholder="<?= e(t('act.search')) ?>"></label>
            <form method="get" action="index.php" class="inline">
                <input type="hidden" name="p" value="logs">
                <select name="limit" data-autosubmit aria-label="limit">
                    <?php foreach ($limits as $n): ?><option value="<?= $n ?>" <?= $n === $limit ? 'selected' : '' ?>><?= $n ?> <?= e(t('log.entries')) ?></option><?php endforeach; ?>
                </select>
            </form>
        </div>
    </div>
    <div class="table-wrap">
        <table class="table logs" id="logs">
            <thead><tr><th><?= e(t('col.time')) ?></th><th><?= e(t('col.nick')) ?></th><th><?= e(t('log.event')) ?></th></tr></thead>
            <tbody>
            <?php foreach ($entries as $en):
                $k = (int) ($en['kind'] ?? 0);
                $cls = [1 => 'ok', 2 => 'off', 3 => 'warn', 4 => 'bad'][$k] ?? '';
            ?>
                <tr data-level="<?= $k ?>">
                    <td class="mono small nowrap"><?= e(date('Y-m-d H:i:s', (int) ($en['time'] ?? 0))) ?></td>
                    <td><strong><?= e($en['nick'] ?? '') ?></strong></td>
                    <td><span class="badge <?= e($cls) ?>"><?= e(t('lg.' . $k)) ?></span></td>
                </tr>
            <?php endforeach; ?>
            <?php if ($entries === []): ?><tr><td colspan="3" class="empty"><?= e(t('empty.logs')) ?></td></tr><?php endif; ?>
            </tbody>
        </table>
    </div>
</section>
