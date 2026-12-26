<?php /** @var string $content */ ?>
<!doctype html>
<html lang="<?= e($lang ?? 'pl') ?>">
<head>
    <meta charset="utf-8">
    <meta name="viewport" content="width=device-width, initial-scale=1">
    <meta name="color-scheme" content="dark">
    <title><?= e($title ?? 'Voxly Web') ?> · Voxly</title>
    <link rel="icon" href="<?= e(asset('favicon.svg')) ?>" type="image/svg+xml">
    <link rel="stylesheet" href="<?= e(asset('css/app.css')) ?>">
</head>
<body class="auth">
    <main class="auth-wrap">
        <?php foreach (($flash ?? []) as $f): ?>
            <div class="toast <?= e($f['type']) ?>" role="status"><?= e($f['message']) ?></div>
        <?php endforeach; ?>
        <?= $content ?>
        <p class="auth-foot">© <?= date('Y') ?> · Voxly Web v<?= e(\Voxly\Web\App::VERSION) ?></p>
    </main>
    <script src="<?= e(asset('js/app.js')) ?>" defer></script>
</body>
</html>
