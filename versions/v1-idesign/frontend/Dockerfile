# Stage 1: Build Angular 19 production bundle
FROM node:22-alpine AS build
WORKDIR /app

COPY package.json package-lock.json* ./
RUN if [ -f package-lock.json ]; then npm ci --no-audit --no-fund; else npm install --no-audit --no-fund; fi

COPY angular.json tsconfig.json tsconfig.app.json ./
COPY src ./src
RUN npm run build

# Stage 2: Serve static SPA + reverse proxy /api/ and /health via Nginx
FROM nginx:1.27-alpine AS runtime
RUN rm -rf /usr/share/nginx/html/*

COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist/scratchboard-frontend/browser /usr/share/nginx/html

EXPOSE 80
CMD ["nginx", "-g", "daemon off;"]
