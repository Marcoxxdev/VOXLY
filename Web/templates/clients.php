<?php
$online = $view === 'online';
$rows = $online ? $users : $clients;
$act = e(url('clients', $online ? [] : ['view' => 'all']));
$lobbyId = 1;
foreach ($channels as $c) {
    if (!empty($c['isLobby'])) { $lobbyId = (int) $c['id']; }
}
?>
<nav class="tabs" aria-label="<?= e(t('nav.clients')) ?>">
    <a class="<?= $online ? 'active' : '' ?>" href="<?= e(url('clients')) ?>"><?= icon('users', 16) ?> <?= e(t('cli.tab_online')) ?></a>
    <a class="<?= !$online ? 'active' : '' ?>" href="<?= e(url('clients', ['view' => 'all'])) ?>"><?= icon('moon', 16) ?> <?= e(t('cli.tab_all')) ?></a>
</nav>
<section class="card">
    <div class="card-head">
        <h2><?= icon('users', 18) ?> <?= e($online ? t('cli.online') : t('cli.registry')) ?> <span class="badge"><?= count($rows) ?></span></h2>
        <label class="search"><?= icon('search', 15) ?><input type="search" data-filter="#clients" placeholder="<?= e(t('act.search')) ?>"></label>
    </div>
    <div class="table-wrap">
        <table class="table" id="clients">
        <?php if ($online): ?>
            <thead><tr>
                <th><?= e(t('col.nick')) ?></th><th><?= e(t('col.channel')) ?></th><th><?= e(t('col.rank')) ?></th>
                <th class="hide-sm"><?= e(t('col.game')) ?></th><th class="hide-sm">IP</th><th class="right"><?= e(t('col.actions')) ?></th>
            </tr></thead>
            <tbody>
            <?php foreach ($users as $u):
                $cid = (int) ($u['clientId'] ?? 0);
                $uid = (int) $u['id'];
                $inLobby = (int) $u['channelId'] === $lobbyId;
            ?>
                <tr>
                    <td><strong><?= e($u['nick']) ?></strong> <?php if (!empty($u['afk'])): ?><span class="badge">AFK</span><?php endif; ?></td>
                    <td><?= e($chNames[$u['channelId']] ?? '#' . (int) $u['channelId']) ?></td>
                    <td><?= rank_badge((int) ($u['rank'] ?? 0), $ranks) ?></td>
                    <td class="muted hide-sm"><?= e(v($u, 'game')) ?></td>
                    <td class="mono hide-sm"><?= e(v($u, 'address', '—')) ?></td>
                    <td class="right actions">
                        <button class="btn btn-sm btn-icon" type="button" title="<?= e(t('act.move')) ?>" data-dialog="move" data-uid="<?= $uid ?>" data-nick="<?= e($u['nick']) ?>" data-current="<?= (int) $u['channelId'] ?>" data-channelname="<?= e($chNames[$u['channelId']] ?? '') ?>"><?= icon('move', 15) ?></button>
                        <?php if (!$inLobby): ?>
                        <form method="post" action="<?= $act ?>" class="inline">
                            <?= csrf_field() ?><input type="hidden" name="action" value="lobby"><input type="hidden" name="uid" value="<?= $uid ?>">
                            <button class="btn btn-sm btn-icon" title="<?= e(t('act.lobby')) ?>"><?= icon('up', 15) ?></button>
                        </form>
                        <?php endif; ?>
                        <?php if ($cid > 0): ?>
                        <button class="btn btn-sm btn-icon" type="button" title="<?= e(t('act.rank')) ?>" data-dialog="rank" data-cid="<?= $cid ?>" data-nick="<?= e($u['nick']) ?>" data-rank="<?= (int) $u['rank'] ?>"><?= icon('shield', 15) ?></button>
                        <?php endif; ?>
                        <form method="post" action="<?= $act ?>" class="inline" data-confirm="<?= e(t('confirm.disconnect', $u['nick'])) ?>">
                            <?= csrf_field() ?><input type="hidden" name="action" value="kick"><input type="hidden" name="uid" value="<?= $uid ?>">
                            <button class="btn btn-sm btn-icon" title="<?= e(t('act.disconnect')) ?>"><?= icon('kick', 15) ?></button>
                        </form>
                        <?php if ($cid > 0): ?>
                        <form method="post" action="<?= $act ?>" class="inline" data-confirm="<?= e(t('confirm.ban', $u['nick'])) ?>">
                            <?= csrf_field() ?><input type="hidden" name="action" value="ban"><input type="hidden" name="cid" value="<?= $cid ?>">
                            <button class="btn btn-sm btn-icon btn-danger" title="<?= e(t('act.ban')) ?>"><?= icon('ban', 15) ?></button>
                        </form>
                        <?php endif; ?>
                    </td>
                </tr>
            <?php endforeach; ?>
            <?php if ($users === []): ?><tr><td colspan="6" class="empty"><?= e(t('empty.clients')) ?></td></tr><?php endif; ?>
            </tbody>
        <?php else: ?>
            <thead><tr>
                <th><?= e(t('col.nick')) ?></th><th><?= e(t('col.status')) ?></th><th><?= e(t('col.rank')) ?></th>
                <th class="hide-sm"><?= e(t('col.last_seen')) ?></th><th class="hide-sm"><?= e(t('col.first_seen')) ?></th><th class="right"><?= e(t('col.actions')) ?></th>
            </tr></thead>
            <tbody>
            <?php foreach ($clients as $c):
                $cid = (int) $c['id'];
                $isOn = !empty($c['online']);
                $banned = !empty($c['banned']);
                $rank = (int) ($c['rank'] ?? 0);
                $adminCh = (int) ($c['adminChannelId'] ?? -1);
            ?>
                <tr>
                    <td><strong><?= e($c['nick']) ?></strong></td>
                    <td>
                        <?php if ($banned): ?><span class="badge bad"><?= e(t('st.banned')) ?></span>
                        <?php elseif ($isOn): ?><span class="badge ok"><?= e(t('st.online')) ?></span>
                        <?php else: ?><span class="badge off"><?= e(t('st.offline')) ?></span><?php endif; ?>
                    </td>
                    <td><?= rank_badge($rank, $ranks) ?><?php if ($rank === 1 && $adminCh >= 0): ?> <span class="muted small"><?= e($chNames[$adminCh] ?? '#' . $adminCh) ?></span><?php endif; ?></td>
                    <td class="nowrap hide-sm"><?= $isOn ? e(t('st.now')) : e(dt((int) ($c['lastSeen'] ?? 0))) ?></td>
                    <td class="nowrap hide-sm"><?= e(dt((int) ($c['firstSeen'] ?? 0))) ?></td>
                    <td class="right actions">
                        <button class="btn btn-sm btn-icon" type="button" title="<?= e(t('act.rank')) ?>" data-dialog="rank" data-cid="<?= $cid ?>" data-nick="<?= e($c['nick']) ?>" data-rank="<?= $rank ?>" data-admin_channel="<?= $adminCh ?>"><?= icon('shield', 15) ?></button>
                        <?php if ($isOn): ?>
                        <form method="post" action="<?= $act ?>" class="inline" data-confirm="<?= e(t('confirm.disconnect', $c['nick'])) ?>">
                            <?= csrf_field() ?><input type="hidden" name="action" value="disconnect"><input type="hidden" name="cid" value="<?= $cid ?>">
                            <button class="btn btn-sm btn-icon" title="<?= e(t('act.disconnect')) ?>"><?= icon('kick', 15) ?></button>
                        </form>
                        <?php endif; ?>
                        <?php if ($banned): ?>
                        <form method="post" action="<?= $act ?>" class="inline">
                            <?= csrf_field() ?><input type="hidden" name="action" value="unban"><input type="hidden" name="cid" value="<?= $cid ?>">
                            <button class="btn btn-sm" title="<?= e(t('act.unban')) ?>"><?= e(t('act.unban')) ?></button>
                        </form>
                        <?php else: ?>
                        <form method="post" action="<?= $act ?>" class="inline" data-confirm="<?= e(t('confirm.ban', $c['nick'])) ?>">
                            <?= csrf_field() ?><input type="hidden" name="action" value="ban"><input type="hidden" name="cid" value="<?= $cid ?>">
                            <button class="btn btn-sm btn-icon btn-danger" title="<?= e(t('act.ban')) ?>"><?= icon('ban', 15) ?></button>
                        </form>
                        <?php endif; ?>
                        <?php if (!$isOn): ?>
                        <form method="post" action="<?= $act ?>" class="inline" data-confirm="<?= e(t('confirm.forget', $c['nick'])) ?>">
                            <?= csrf_field() ?><input type="hidden" name="action" value="forget"><input type="hidden" name="cid" value="<?= $cid ?>">
                            <button class="btn btn-sm btn-icon btn-danger" title="<?= e(t('act.forget')) ?>"><?= icon('trash', 15) ?></button>
                        </form>
                        <?php endif; ?>
                    </td>
                </tr>
            <?php endforeach; ?>
            <?php if ($clients === []): ?><tr><td colspan="6" class="empty"><?= e(t('empty.registry')) ?></td></tr><?php endif; ?>
            </tbody>
        <?php endif; ?>
        </table>
    </div>
</section>

<dialog id="dlg-move"><form method="post" action="<?= $act ?>" class="stack">
    <?= csrf_field() ?><input type="hidden" name="action" value="move"><input type="hidden" name="uid">
    <h3><?= e(t('act.move')) ?>: <span class="accent" data-fill="nick"></span></h3>
    <p class="muted small"><?= e(t('cli.current_channel')) ?>: <strong data-fill="channelname"></strong></p>
    <label class="field"><span><?= e(t('col.channel')) ?></span>
        <select name="channel" data-exclude="current"><?php foreach ($channels as $ch): ?><option value="<?= (int) $ch['id'] ?>"><?= e($ch['name']) ?></option><?php endforeach; ?></select>
    </label>
    <div class="dialog-actions"><button class="btn btn-ghost" type="button" data-close><?= e(t('act.cancel')) ?></button><button class="btn btn-accent"><?= e(t('act.move')) ?></button></div>
</form></dialog>

<dialog id="dlg-rank"><form method="post" action="<?= $act ?>" class="stack">
    <?= csrf_field() ?><input type="hidden" name="action" value="rank"><input type="hidden" name="cid">
    <h3><?= e(t('act.rank')) ?>: <span class="accent" data-fill="nick"></span></h3>
    <label class="field"><span><?= e(t('col.rank')) ?></span>
        <select name="rank" data-switch-fields="rk">
            <?php foreach ($ranks as $rid => $r): ?><option value="<?= (int) $rid ?>"><?= e($r['name']) ?></option><?php endforeach; ?>
        </select>
    </label>
    <label class="field" data-when="rk" data-value="1" hidden><span><?= e(t('cli.admin_of')) ?></span>
        <select name="admin_channel"><?php foreach ($channels as $ch): ?><option value="<?= (int) $ch['id'] ?>"><?= e($ch['name']) ?></option><?php endforeach; ?></select>
    </label>
    <p class="muted small"><?= e(t('cli.rank_hint')) ?></p>
    <div class="dialog-actions"><button class="btn btn-ghost" type="button" data-close><?= e(t('act.cancel')) ?></button><button class="btn btn-accent"><?= e(t('act.save')) ?></button></div>
</form></dialog>
