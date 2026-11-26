# Dùng cùng họ Debian với server postgres:16 (pg_dump bản Alpine cho kết quả restore lỗi, xem docs/06)
FROM postgres:16
RUN apt-get update && apt-get install -y --no-install-recommends curl tzdata && rm -rf /var/lib/apt/lists/*
COPY backup.sh restore.sh entrypoint.sh /usr/local/bin/
RUN chmod +x /usr/local/bin/backup.sh /usr/local/bin/restore.sh /usr/local/bin/entrypoint.sh
ENV TZ=Asia/Ho_Chi_Minh
ENTRYPOINT ["/usr/local/bin/entrypoint.sh"]
