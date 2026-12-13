<section class="card login-card">
    <div class="brand brand-lg">
        <img src="assets/favicon.svg" alt="" width="44" height="44">
        <div>
            <strong>Voxly Web</strong>
            <span><?= e(t('login.subtitle')) ?></span>
        </div>
    </div>
    <form method="post" action="<?= e(url('login')) ?>" class="stack" autocomplete="off">
        <?= csrf_field() ?>
        <input type="hidden" name="action" value="login">
        <?php if (count($servers) > 1): ?>
            <label class="field">
                <span><?= e(t('login.server')) ?></span>
                <select name="server">
                    <?php foreach ($servers as $i => $s): ?>
                        <option value="<?= (int) $i ?>"><?= e($s['alias']) ?></option>
                    <?php endforeach; ?>
                </select>
            </label>
        <?php else: ?>
            <input type="hidden" name="server" value="0">
            <p class="muted small"><?= icon('server', 15) ?> <?= e($servers[0]['alias'] ?? '') ?></p>
        <?php endif; ?>
        <label class="field">
            <span><?= e(t('login.password')) ?></span>
            <input type="password" name="password" required autofocus autocomplete="current-password">
        </label>
        <button class="btn btn-accent btn-block" type="submit"><?= icon('lock', 16) ?> <?= e(t('login.submit')) ?></button>
    </form>
    <p class="muted small login-hint"><?= e(t('login.hint')) ?></p>
</section>
