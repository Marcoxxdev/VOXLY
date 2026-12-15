<section class="card login-card">
    <h1 class="h2"><?= icon('ban', 22) ?> <?= e($title ?? t('error.title')) ?></h1>
    <p><?= e($message ?? '') ?></p>
    <div class="row gap">
        <a class="btn" href="<?= e(url('dashboard')) ?>"><?= e(t('error.back')) ?></a>
        <?php if (!empty($connection)): ?>
            <a class="btn" href="<?= e(url('servers')) ?>"><?= icon('server', 16) ?> <?= e(t('nav.servers')) ?></a>
            <form method="post" action="<?= e(url('login')) ?>">
                <?= csrf_field() ?>
                <input type="hidden" name="action" value="logout">
                <button class="btn btn-ghost" type="submit"><?= icon('logout', 16) ?> <?= e(t('nav.logout')) ?></button>
            </form>
        <?php endif; ?>
    </div>
</section>
