<section class="card narrow">
    <div class="card-head"><h2><?= icon('settings', 18) ?> <?= e(t('nav.settings')) ?></h2></div>
    <form method="post" action="<?= e(url('settings')) ?>" class="stack">
        <?= csrf_field() ?><input type="hidden" name="action" value="save">
        <label class="field"><span><?= e(t('set.title')) ?></span><input type="text" name="title" value="<?= e(v($s, 'title')) ?>" maxlength="<?= (int) ($s['maxTitle'] ?? 40) ?>" placeholder="<?= e(t('set.title_ph')) ?>"></label>
        <label class="field"><span><?= e(t('set.max_users')) ?> (1-<?= (int) ($s['maxUsersLimit'] ?? 200) ?>)</span><input type="number" name="maxUsers" min="1" max="<?= (int) ($s['maxUsersLimit'] ?? 200) ?>" value="<?= (int) ($s['maxUsers'] ?? 30) ?>" required></label>
        <label class="field"><span><?= e(t('set.max_desc')) ?> (<?= (int) ($s['minChannelDesc'] ?? 50) ?>-<?= (int) ($s['maxChannelDescLimit'] ?? 2000) ?>)</span><input type="number" name="maxChannelDesc" min="<?= (int) ($s['minChannelDesc'] ?? 50) ?>" max="<?= (int) ($s['maxChannelDescLimit'] ?? 2000) ?>" value="<?= (int) ($s['maxChannelDesc'] ?? 1000) ?>" required><small class="small muted"><?= e(t('set.max_desc_hint')) ?></small></label>
        <label class="check"><input type="checkbox" name="pw_enabled" value="1" <?= !empty($s['serverPasswordEnabled']) ? 'checked' : '' ?>> <?= e(t('set.pw_enabled')) ?></label>
        <label class="field"><span><?= e(t('set.pw_new')) ?> <?= !empty($s['hasServerPassword']) ? '<span class="badge accent">' . e(t('set.pw_saved')) . '</span>' : '' ?></span>
            <input type="text" name="pw" maxlength="<?= (int) ($s['maxPassword'] ?? 64) ?>" autocomplete="off" placeholder="<?= e(t('set.pw_keep')) ?>"></label>
        <div class="dialog-actions"><button class="btn btn-accent" type="submit"><?= e(t('act.save')) ?></button></div>
    </form>
</section>
