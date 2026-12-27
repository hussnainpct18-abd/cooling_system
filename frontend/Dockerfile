# Frontend image: React build served by nginx. Build from the FRONTEND folder:
#   docker build -t storage-alerts-web frontend

# ---------- 1) Build stage: Node 24 (jsdom/vite need a recent Node) ----------
FROM node:26-alpine AS build
WORKDIR /web
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
# Empty base URL = the app calls /api on its own origin; nginx forwards it to the API.
ENV VITE_API_BASE_URL=
RUN npm run build

# ---------- 2) Serve stage: tiny nginx with the built files ----------
FROM nginx:alpine AS runtime
COPY docker/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /web/dist /usr/share/nginx/html
EXPOSE 80
