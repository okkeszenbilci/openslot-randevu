# İşletme siteleri: PHP-FPM. Önündeki Caddy statik dosyaları kendisi sunar, .php isteklerini buraya iletir (sites:9000).
FROM php:8.3-fpm-alpine

# opcache: derlenmiş betikler bellekte tutulur. pdo_sqlite: site içerikleri (galeri, metinler) için; PHP ile birlikte gelir.
# gd (JPEG, PNG, WebP): yüklenen galeri fotoğrafları küçültülür, yönü düzeltilir ve WebP olarak saklanır.
# Derleme paketleri kurulumdan sonra silinir; yalnızca çalışma kitaplıkları kalır.
RUN apk add --no-cache libjpeg-turbo libpng libwebp \
    && apk add --no-cache --virtual .gd-derleme libjpeg-turbo-dev libpng-dev libwebp-dev zlib-dev \
    && docker-php-ext-configure gd --with-jpeg --with-webp \
    && docker-php-ext-install gd opcache \
    && apk del .gd-derleme \
    && mv "$PHP_INI_DIR/php.ini-production" "$PHP_INI_DIR/php.ini"

COPY docker/php.ini "$PHP_INI_DIR/conf.d/zz-openslot.ini"
COPY docker/fpm.conf /usr/local/etc/php-fpm.d/zz-openslot.conf

WORKDIR /app
COPY src/ /app/src/
COPY templates/ /app/templates/
COPY public/ /app/public/
# Tek seferlik bakım komutları (ör. bin/donustur.php: eski galeri yüklemelerini WebP'ye çevirir).
COPY bin/ /app/bin/

# Yazılabilir veri: önbellek, site içeriği (SQLite) ve galeri görselleri. Canlıda /app/var kalıcı birimdir (yedeklenir).
# Süreç www-data kullanıcısıyla çalışır (kök değil).
RUN mkdir -p /app/var/cache /app/var/data /app/var/uploads && chown -R www-data:www-data /app/var
USER www-data
