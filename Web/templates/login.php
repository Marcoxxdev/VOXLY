<section class="card login-card">
    <div class="brand brand-lg">
        <img src="assets/favicon.svg" alt="" width="44" height="44">
        <div>
            <strong>Voxly Web</strong>
            <span><?= e(t($setup ? 'login.setup_subtitle' : 'login.subtitle')) ?></span>
        </div>
    </div>
<?php if ($setup): ?>
    <p class="muted small"><?= e(t('login.setup_hint')) ?></p>
    <form method="post" action="<?= e(url('login')) ?>" class="stack" autocomplete="off">
        <?= csrf_field() ?>
        <input type="hidden" name="action" value="setup">
        <label class="field">
            <span><?= e(t('login.setup_code')) ?></span>
            <input type="text" name="code" required autofocus autocomplete="off" spellcheck="false" placeholder="storage/setup.code">
        </label>
        <label class="field">
            <span><?= e(t('login.new_password')) ?> (<?= e(t('acc.min', \Voxly\Web\Support\Account::MIN_PASSWORD)) ?>)</span>
            <input type="password" name="password" required minlength="<?= \Voxly\Web\Support\Account::MIN_PASSWORD ?>" autocomplete="new-password">
        </label>
        <label class="field">
            <span><?= e(t('acc.repeat')) ?></span>
            <input type="password" name="again" required minlength="<?= \Voxly\Web\Support\Account::MIN_PASSWORD ?>" autocomplete="new-password">
        </label>
        <button class="btn btn-accent btn-block" type="submit"><?= icon('lock', 16) ?> <?= e(t('login.setup_submit')) ?></button>
    </form>
<?php else: ?>
    <form method="post" action="<?= e(url('login')) ?>" class="stack" autocomplete="off">
        <?= csrf_field() ?>
        <input type="hidden" name="action" value="login">
        <label class="field">
            <span><?= e(t('login.password')) ?></span>
            <input type="password" name="password" required autofocus autocomplete="current-password">
        </label>
        <button class="btn btn-accent btn-block" type="submit"><?= icon('lock', 16) ?> <?= e(t('login.submit')) ?></button>
    </form>
    <p class="muted small login-hint"><?= e(t('login.hint')) ?></p>
<?php endif; ?>
</section>
