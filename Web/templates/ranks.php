<?php
$builtin = [[0, 'rk.user_d'], [1, 'rk.ca_d'], [2, 'rk.admin_d']];
$allMap = \Voxly\Web\Support\Ranks::map($custom);
$act = e(url('ranks'));
$full = count($custom) >= $maxCustom;
?>
<section class="card">
    <div class="card-head"><h2><?= icon('shield', 18) ?> <?= e(t('rk.builtin')) ?></h2></div>
    <div class="table-wrap"><table class="table">
        <tbody>
        <?php foreach ($builtin as [$rid, $desc]): ?>
            <tr><td><?= rank_badge($rid, $allMap) ?></td><td class="muted"><?= e(t($desc)) ?></td></tr>
        <?php endforeach; ?>
        </tbody>
    </table></div>
</section>
<section class="card">
    <div class="card-head">
        <h2><?= icon('shield', 18) ?> <?= e(t('rk.custom')) ?> <span class="badge"><?= count($custom) ?> / <?= $maxCustom ?></span></h2>
        <button class="btn btn-accent btn-sm" type="button" data-dialog="save" <?= $full ? 'disabled title="' . e(t('rk.limit')) . '"' : '' ?>><?= icon('plus', 15) ?> <?= e(t('rk.add')) ?></button>
    </div>
    <p class="muted small section"><?= e(t('rk.hint', $maxCustom)) ?></p>
    <div class="table-wrap">
        <table class="table">
            <thead><tr><th><?= e(t('col.rank')) ?></th><th><?= e(t('rk.perms')) ?></th><th class="right"><?= e(t('col.actions')) ?></th></tr></thead>
            <tbody>
            <?php foreach ($custom as $r):
                $mask = (int) $r['perms'];
            ?>
                <tr>
                    <td><?= rank_badge((int) $r['id'], $allMap) ?></td>
                    <td>
                        <?php $any = false; foreach ($perms as $p): if ($mask & (int) $p['bit']): $any = true; ?>
                            <span class="badge" title="<?= e(t('perm.' . strtolower($p['key']) . '_d')) ?>"><?= e(t('perm.' . strtolower($p['key']))) ?></span>
                        <?php endif; endforeach; ?>
                        <?php if (!$any): ?><span class="muted small"><?= e(t('rk.noperms')) ?></span><?php endif; ?>
                    </td>
                    <td class="right actions">
                        <button class="btn btn-sm btn-icon" type="button" title="<?= e(t('act.edit')) ?>" data-dialog="save"
                            data-id="<?= (int) $r['id'] ?>" data-name="<?= e($r['name']) ?>" data-color="<?= e(\Voxly\Web\Support\Format::color((string) $r['color'], '#3b82f6')) ?>" data-perms="<?= $mask ?>"><?= icon('edit', 15) ?></button>
                        <form method="post" action="<?= $act ?>" class="inline" data-confirm="<?= e(t('rk.delete_q', $r['name'])) ?>">
                            <?= csrf_field() ?><input type="hidden" name="action" value="delete"><input type="hidden" name="id" value="<?= (int) $r['id'] ?>">
                            <button class="btn btn-sm btn-icon btn-danger" title="<?= e(t('act.delete')) ?>"><?= icon('trash', 15) ?></button>
                        </form>
                    </td>
                </tr>
            <?php endforeach; ?>
            <?php if ($custom === []): ?><tr><td colspan="3" class="empty"><?= e(t('rk.empty')) ?></td></tr><?php endif; ?>
            </tbody>
        </table>
    </div>
</section>

<dialog id="dlg-save"><form method="post" action="<?= $act ?>" class="stack">
    <?= csrf_field() ?><input type="hidden" name="action" value="save"><input type="hidden" name="id" value="255">
    <h3><?= e(t('rk.rank')) ?></h3>
    <div class="grid-2">
        <label class="field"><span><?= e(t('rk.name')) ?></span><input type="text" name="name" required maxlength="<?= (int) $maxName ?>"></label>
        <label class="field"><span><?= e(t('rk.color')) ?></span><input type="color" name="color" value="#3b82f6"></label>
    </div>
    <fieldset class="boxes">
        <legend><?= e(t('rk.perms')) ?></legend>
        <?php foreach ($perms as $p): ?>
            <label class="check check-col">
                <input type="checkbox" name="perm[]" value="<?= (int) $p['bit'] ?>" data-bits="perms">
                <span><strong><?= e(t('perm.' . strtolower($p['key']))) ?></strong><br><small class="muted"><?= e(t('perm.' . strtolower($p['key']) . '_d')) ?></small></span>
            </label>
        <?php endforeach; ?>
    </fieldset>
    <div class="dialog-actions"><button class="btn btn-ghost" type="button" data-close><?= e(t('act.cancel')) ?></button><button class="btn btn-accent"><?= e(t('act.save')) ?></button></div>
</form></dialog>
