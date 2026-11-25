FROM postgres:16
# Debian 13 tách tên múi giờ cũ (Asia/Saigon) sang tzdata-legacy; client JVM/Windows ở VN hay gửi tên này
RUN apt-get update && apt-get install -y --no-install-recommends tzdata-legacy && rm -rf /var/lib/apt/lists/*
