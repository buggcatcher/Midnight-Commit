# Intestazioni inoltrate al backend (incluso da nginx.conf).
# $http_host e non $host: $host perde la porta (localhost invece di localhost:8080) e il backend
# costruirebbe l'indirizzo di ritorno per Twitch sbagliato (http://localhost/signin-twitch).
proxy_set_header Host $http_host;
proxy_set_header X-Real-IP $remote_addr;
proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
proxy_set_header X-Forwarded-Proto $scheme;
proxy_set_header X-Forwarded-Host $http_host;
proxy_http_version 1.1;
proxy_read_timeout 30s;
