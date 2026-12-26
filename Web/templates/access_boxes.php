<?php /** Pola wyboru rang z dostępem do kanału: wartość = bit (1 << numer rangi). Admin zawsze ma dostęp. @var array $ranks */ ?>
<fieldset class="boxes" data-lobby-hide>
    <legend><?= e(t('chan.access')) ?></legend>
    <?php foreach ($ranks as $rid => $r): $bit = 1 << (int) $rid; $always = (int) $rid === 2; ?>
        <label class="check">
            <input type="checkbox" name="access[]" value="<?= $bit ?>" data-bits="access" <?= $always ? 'disabled' : '' ?> checked>
            <?= rank_badge((int) $rid, $ranks) ?>
        </label>
    <?php endforeach; ?>
</fieldset>
