# İşletme siteleri: PHP-FPM. Önündeki Caddy statik dosyaları kendisi sunar, .php isteklerini buraya iletir (sites:9000).
FROM php:8.3-fpm-alpine

# opcache: derlenmiş betikler bellekte tutulur. pdo_sqlite: site içerikleri (galeri, metinler) için; PHP ile birlikte gelir.
RUN docker-php-ext-install opcache \
    && mv "$PHP_INI_DIR/php.ini-production" "$PHP_INI_DIR/php.ini"

COPY docker/php.ini "$PHP_INI_DIR/conf.d/zz-openslot.ini"
COPY docker/fpm.conf /usr/local/etc/php-fpm.d/zz-openslot.conf

WORKDIR /app
COPY src/ /app/src/
COPY public/ /app/public/

# Önbellek dizini; süreç www-data kullanıcısıyla çalışır (kök değil).
RUN mkdir -p /app/var/cache && chown -R www-data:www-data /app/var
USER www-data
