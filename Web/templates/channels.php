<?php
$act = e(url('channels'));
$lobbyCount = 0;
?>
<section class="card">
    <div class="card-head">
        <h2><?= icon('channel', 18) ?> <?= e(t('nav.channels')) ?> <span class="badge"><?= count($channels) ?></span></h2>
        <button class="btn btn-accent btn-sm" type="button" data-dialog="create"><?= icon('plus', 15) ?> <?= e(t('chan.create')) ?></button>
    </div>
    <p class="muted small section"><?= icon('grip', 14) ?> <?= e(t('chan.drag_hint')) ?></p>
    <div class="table-wrap">
        <table class="table" id="channels-table">
            <thead><tr>
                <th class="grip-col"></th><th><?= e(t('col.name')) ?></th><th class="hide-sm">ID</th><th class="hide-sm"><?= e(t('col.users')) ?></th>
                <th class="hide-sm"><?= e(t('chan.access')) ?></th><th class="right"><?= e(t('col.actions')) ?></th>
            </tr></thead>
            <tbody>
            <?php foreach ($channels as $i => $ch):
                $id = (int) $ch['id'];
                $lobby = !empty($ch['isLobby']);
                $mask = (int) ($ch['access'] ?? 7);
            ?>
                <tr data-cid="<?= $id ?>" data-index="<?= $i ?>">
                    <td class="grip-col"><span class="grip" title="<?= e(t('chan.drag')) ?>"><?= icon('grip', 16) ?></span></td>
                    <td><span class="indent"><?= swatch((string) ($ch['color'] ?? '')) ?> <strong><?= e($ch['name']) ?></strong>
                        <?php if (!empty($ch['hasPassword'])): ?><?= icon('lock', 13) ?><?php endif; ?>
                        <?php if ($lobby): ?><span class="badge accent"><?= e(t('chan.lobby')) ?></span><?php endif; ?></span></td>
                    <td class="muted hide-sm">#<?= $id ?></td>
                    <td class="hide-sm"><?= (int) ($ch['users'] ?? 0) ?></td>
                    <td class="hide-sm">
                        <?php if ($lobby): ?><span class="muted small"><?= e(t('chan.everyone')) ?></span>
                        <?php else: foreach ($ranks as $rid => $r): if ($mask & (1 << (int) $rid)): ?><?= rank_badge((int) $rid, $ranks) ?> <?php endif; endforeach; endif; ?>
                    </td>
                    <td class="right actions">
                        <button class="btn btn-sm btn-icon btn-ghost" type="button" title="<?= e(t('act.move_up')) ?>" data-move data-cid="<?= $id ?>" data-index="<?= $i - 1 ?>" <?= $i === 0 ? 'disabled' : '' ?>><?= icon('up', 15) ?></button>
                        <button class="btn btn-sm btn-icon btn-ghost" type="button" title="<?= e(t('act.move_down')) ?>" data-move data-cid="<?= $id ?>" data-index="<?= $i + 1 ?>" <?= $i === count($channels) - 1 ? 'disabled' : '' ?>><?= icon('down', 15) ?></button>
                        <button class="btn btn-sm btn-icon" type="button" title="<?= e(t('act.edit')) ?>" data-dialog="edit"
                            data-id="<?= $id ?>" data-name="<?= e($ch['name']) ?>" data-color="<?= e(\Voxly\Web\Support\Format::color((string) ($ch['color'] ?? ''), '#3b82f6')) ?>"
                            data-access="<?= $mask ?>" data-lobby="<?= $lobby ? '1' : '0' ?>"><?= icon('edit', 15) ?></button>
                        <?php if (!$lobby): ?>
                        <form method="post" action="<?= $act ?>" class="inline" data-confirm="<?= e(t('confirm.delete_channel', $ch['name'])) ?>">
                            <?= csrf_field() ?><input type="hidden" name="action" value="delete"><input type="hidden" name="id" value="<?= $id ?>">
                            <button class="btn btn-sm btn-icon btn-danger" title="<?= e(t('act.delete')) ?>"><?= icon('trash', 15) ?></button>
                        </form>
                        <?php endif; ?>
                    </td>
                </tr>
            <?php endforeach; ?>
            </tbody>
        </table>
    </div>
    <form id="dnd-form" method="post" action="<?= $act ?>" hidden>
        <?= csrf_field() ?><input type="hidden" name="action" value="move"><input type="hidden" name="id"><input type="hidden" name="index">
    </form>
</section>

<dialog id="dlg-create"><form method="post" action="<?= $act ?>" class="stack">
    <?= csrf_field() ?><input type="hidden" name="action" value="create">
    <h3><?= e(t('chan.create')) ?></h3>
    <div class="grid-2">
        <label class="field"><span><?= e(t('col.name')) ?></span><input type="text" name="name" required maxlength="32"></label>
        <label class="field"><span><?= e(t('col.color')) ?></span><input type="color" name="color" value="#3b82f6"></label>
    </div>
    <label class="field"><span><?= e(t('field.password')) ?> (<?= e(t('field.optional')) ?>)</span><input type="text" name="password" maxlength="64" autocomplete="off"></label>
    <?php partial('access_boxes', ['ranks' => $ranks]); ?>
    <div class="dialog-actions"><button class="btn btn-ghost" type="button" data-close><?= e(t('act.cancel')) ?></button><button class="btn btn-accent"><?= e(t('act.create')) ?></button></div>
</form></dialog>

<dialog id="dlg-edit"><form method="post" action="<?= $act ?>" class="stack">
    <?= csrf_field() ?><input type="hidden" name="action" value="edit"><input type="hidden" name="id">
    <h3><?= e(t('chan.edit')) ?>: <span class="accent" data-fill="name"></span></h3>
    <div class="grid-2">
        <label class="field"><span><?= e(t('col.name')) ?></span><input type="text" name="name" required maxlength="32"></label>
        <label class="field"><span><?= e(t('col.color')) ?></span><input type="color" name="color" value="#3b82f6"></label>
    </div>
    <label class="field" data-lobby-hide><span><?= e(t('field.password')) ?></span>
        <select name="pwmode" data-switch-fields="pw">
            <option value="keep"><?= e(t('pw.keep')) ?></option><option value="set"><?= e(t('pw.set')) ?></option><option value="remove"><?= e(t('pw.remove')) ?></option>
        </select>
    </label>
    <label class="field" data-when="pw" data-value="set" hidden><span><?= e(t('field.new_password')) ?></span><input type="text" name="password" maxlength="64" autocomplete="off"></label>
    <?php partial('access_boxes', ['ranks' => $ranks]); ?>
    <div class="dialog-actions"><button class="btn btn-ghost" type="button" data-close><?= e(t('act.cancel')) ?></button><button class="btn btn-accent"><?= e(t('act.save')) ?></button></div>
</form></dialog>
