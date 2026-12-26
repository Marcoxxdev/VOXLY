<?php $act = e(url('servers')); ?>
<section class="card">
    <div class="card-head">
        <h2><?= icon('server', 18) ?> <?= e(t('nav.servers')) ?> <span class="badge"><?= count($servers) ?></span></h2>
        <button class="btn btn-accent btn-sm" type="button" data-dialog="add"><?= icon('plus', 15) ?> <?= e(t('srv.add')) ?></button>
    </div>
    <p class="muted small section"><?= e(t('srv.hint')) ?></p>
    <div class="table-wrap">
        <table class="table">
            <thead><tr><th><?= e(t('col.name')) ?></th><th><?= e(t('srv.address')) ?></th><th class="hide-sm"><?= e(t('srv.added_at')) ?></th><th class="right"><?= e(t('col.actions')) ?></th></tr></thead>
            <tbody>
            <?php foreach ($servers as $id => $s): $isActive = $id === $activeId; ?>
                <tr>
                    <td><strong><?= e($s['alias']) ?></strong> <?php if ($isActive): ?><span class="badge accent"><?= e(t('srv.active')) ?></span><?php endif; ?></td>
                    <td class="mono"><?= e($s['scheme'] . '://' . $s['host'] . ':' . $s['port']) ?></td>
                    <td class="nowrap hide-sm"><?= e(dt((int) ($s['added'] ?? 0))) ?></td>
                    <td class="right actions">
                        <?php if (!$isActive): ?>
                        <form method="post" action="<?= $act ?>" class="inline">
                            <?= csrf_field() ?><input type="hidden" name="action" value="switch"><input type="hidden" name="id" value="<?= e($id) ?>">
                            <button class="btn btn-sm"><?= e(t('srv.open')) ?></button>
                        </form>
                        <?php endif; ?>
                        <form method="post" action="<?= $act ?>" class="inline">
                            <?= csrf_field() ?><input type="hidden" name="action" value="test"><input type="hidden" name="id" value="<?= e($id) ?>">
                            <button class="btn btn-sm btn-icon" title="<?= e(t('srv.test')) ?>"><?= icon('refresh', 15) ?></button>
                        </form>
                        <button class="btn btn-sm btn-icon" type="button" title="<?= e(t('act.edit')) ?>" data-dialog="edit"
                            data-id="<?= e($id) ?>" data-alias="<?= e($s['alias']) ?>" data-host="<?= e($s['host']) ?>" data-port="<?= (int) $s['port'] ?>" data-scheme="<?= e($s['scheme']) ?>"><?= icon('edit', 15) ?></button>
                        <form method="post" action="<?= $act ?>" class="inline" data-confirm="<?= e(t('srv.delete_q', $s['alias'])) ?>">
                            <?= csrf_field() ?><input type="hidden" name="action" value="delete"><input type="hidden" name="id" value="<?= e($id) ?>">
                            <button class="btn btn-sm btn-icon btn-danger" title="<?= e(t('act.delete')) ?>"><?= icon('trash', 15) ?></button>
                        </form>
                    </td>
                </tr>
            <?php endforeach; ?>
            <?php if ($servers === []): ?>
                <tr><td colspan="4" class="empty"><?= e(t('srv.empty')) ?></td></tr>
            <?php endif; ?>
            </tbody>
        </table>
    </div>
</section>

<dialog id="dlg-add"><form method="post" action="<?= $act ?>" class="stack" autocomplete="off">
    <?= csrf_field() ?><input type="hidden" name="action" value="add">
    <h3><?= e(t('srv.add')) ?></h3>
    <p class="muted small"><?= e(t('srv.form_hint')) ?></p>
    <label class="field"><span><?= e(t('srv.alias')) ?> (<?= e(t('field.optional')) ?>)</span><input type="text" name="alias" maxlength="32" placeholder="Mój serwer"></label>
    <div class="grid-2">
        <label class="field"><span><?= e(t('srv.host')) ?></span><input type="text" name="host" required placeholder="127.0.0.1" spellcheck="false"></label>
        <label class="field"><span><?= e(t('srv.port')) ?></span><input type="number" name="port" min="1" max="65535" value="9050" required></label>
    </div>
    <label class="field"><span><?= e(t('srv.scheme')) ?></span>
        <select name="scheme"><option value="http">http</option><option value="https">https</option></select>
    </label>
    <label class="field"><span><?= e(t('srv.password')) ?></span><input type="password" name="password" required autocomplete="new-password"></label>
    <div class="dialog-actions"><button class="btn btn-ghost" type="button" data-close><?= e(t('act.cancel')) ?></button><button class="btn btn-accent"><?= e(t('srv.connect_add')) ?></button></div>
</form></dialog>

<dialog id="dlg-edit"><form method="post" action="<?= $act ?>" class="stack" autocomplete="off">
    <?= csrf_field() ?><input type="hidden" name="action" value="edit"><input type="hidden" name="id">
    <h3><?= e(t('srv.edit')) ?>: <span class="accent" data-fill="alias"></span></h3>
    <label class="field"><span><?= e(t('srv.alias')) ?></span><input type="text" name="alias" maxlength="32"></label>
    <div class="grid-2">
        <label class="field"><span><?= e(t('srv.host')) ?></span><input type="text" name="host" required spellcheck="false"></label>
        <label class="field"><span><?= e(t('srv.port')) ?></span><input type="number" name="port" min="1" max="65535" required></label>
    </div>
    <label class="field"><span><?= e(t('srv.scheme')) ?></span>
        <select name="scheme"><option value="http">http</option><option value="https">https</option></select>
    </label>
    <label class="field"><span><?= e(t('srv.password')) ?></span><input type="password" name="password" autocomplete="new-password" placeholder="<?= e(t('srv.password_keep')) ?>"></label>
    <div class="dialog-actions"><button class="btn btn-ghost" type="button" data-close><?= e(t('act.cancel')) ?></button><button class="btn btn-accent"><?= e(t('act.save')) ?></button></div>
</form></dialog>
