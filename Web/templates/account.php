<section class="card narrow">
    <div class="card-head"><h2><?= icon('lock', 18) ?> <?= e(t('nav.account')) ?></h2></div>
    <p class="muted small section"><?= e(t('acc.hint')) ?></p>
    <form method="post" action="<?= e(url('account')) ?>" class="stack" autocomplete="off">
        <?= csrf_field() ?><input type="hidden" name="action" value="password">
        <label class="field"><span><?= e(t('acc.old')) ?></span><input type="password" name="old" required autocomplete="current-password"></label>
        <label class="field"><span><?= e(t('login.new_password')) ?> (<?= e(t('acc.min', $min)) ?>)</span><input type="password" name="new" required minlength="<?= (int) $min ?>" autocomplete="new-password"></label>
        <label class="field"><span><?= e(t('acc.repeat')) ?></span><input type="password" name="again" required minlength="<?= (int) $min ?>" autocomplete="new-password"></label>
        <div class="dialog-actions"><button class="btn btn-accent" type="submit"><?= e(t('act.save')) ?></button></div>
    </form>
</section>
