<?php

/*
|--------------------------------------------------------------------------
| 2FAuth portable (jb) - router script for PHP's built-in web server
|--------------------------------------------------------------------------
|
| Started by 2FAuth.exe as:  php -S 127.0.0.1:<port> -t <app>\public <app>\portable\router.php
|
| - rejects requests whose Host header is not this server (DNS rebinding)
| - rejects cross-site GET requests to routes that change state
| - serves /storage/* (account icons) itself, sandboxed and with nosniff
|   (Apache/nginx do this with .htaccess / nginx.conf, php -S cannot)
| - hands everything else to the static files in public/ or to Laravel
|
*/

$allowedHosts = array_filter(array_map(
    fn ($h) => strtolower(trim($h)),
    explode(',', (string) getenv('TWOFAUTH_ALLOWED_HOSTS'))
));
$host = strtolower((string) ($_SERVER['HTTP_HOST'] ?? ''));

if (! in_array($host, $allowedHosts, true)) {
    http_response_code(421);
    header('Content-Type: text/plain; charset=utf-8');
    echo "421 Misdirected Request\n";

    return true;
}

$path = rawurldecode((string) (parse_url((string) ($_SERVER['REQUEST_URI'] ?? '/'), PHP_URL_PATH) ?: '/'));

// No NUL bytes, backslashes or colons (Windows alternate data streams, drive letters)
if (preg_match('/[\x00\\\\:]/', $path)) {
    http_response_code(400);

    return true;
}

// GET routes with side effects must not be triggered from another site (link, img, redirect)
$fetchSite      = strtolower((string) ($_SERVER['HTTP_SEC_FETCH_SITE'] ?? ''));
$sideEffectGets = ['/user/logout', '/system/latestRelease', '/system/optimize', '/system/clear-cache'];

if (in_array($fetchSite, ['cross-site', 'same-site'], true) && in_array(rtrim($path, '/'), $sideEffectGets, true)) {
    http_response_code(403);

    return true;
}

// Account icons and other public storage files
if (str_starts_with($path, '/storage/')) {
    $base = realpath(getenv('TWOFAUTH_DATA_DIR') . DIRECTORY_SEPARATOR . 'storage' . DIRECTORY_SEPARATOR . 'app' . DIRECTORY_SEPARATOR . 'public');
    $file = $base ? realpath($base . str_replace('/', DIRECTORY_SEPARATOR, substr($path, strlen('/storage')))) : false;
    $mime = [
        'svg'  => 'image/svg+xml',
        'png'  => 'image/png',
        'jpg'  => 'image/jpeg',
        'jpeg' => 'image/jpeg',
        'gif'  => 'image/gif',
        'webp' => 'image/webp',
        'bmp'  => 'image/bmp',
        'ico'  => 'image/x-icon',
    ];
    $ext = $file ? strtolower(pathinfo($file, PATHINFO_EXTENSION)) : '';

    if (! $file || ! str_starts_with($file, $base . DIRECTORY_SEPARATOR) || ! is_file($file) || ! isset($mime[$ext])) {
        http_response_code(404);

        return true;
    }

    header('Content-Type: ' . $mime[$ext]);
    header('Content-Length: ' . filesize($file));
    header('X-Content-Type-Options: nosniff');
    header("Content-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; sandbox");
    header('Cache-Control: private, max-age=86400');
    readfile($file);

    return true;
}

$public = realpath(dirname(__DIR__) . DIRECTORY_SEPARATOR . 'public');

// Static files from public/ (build assets, favicon ...) are served by php -S itself
if ($path !== '/') {
    $static = realpath($public . str_replace('/', DIRECTORY_SEPARATOR, $path));

    if ($static && str_starts_with($static, $public . DIRECTORY_SEPARATOR) && is_file($static)
        && strtolower(pathinfo($static, PATHINFO_EXTENSION)) !== 'php') {
        return false;
    }
}

header('Referrer-Policy: same-origin');
header('X-Content-Type-Options: nosniff');

require $public . DIRECTORY_SEPARATOR . 'index.php';
