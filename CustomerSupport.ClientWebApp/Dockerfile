FROM node:24-alpine AS build
WORKDIR /app

COPY package.json package-lock.json ./
RUN npm ci
COPY . .

ARG VITE_SUPPORT_API_URL=/api
ARG VITE_SIGNALR_URL=/notifications/hubs/ticket-notifications
ENV VITE_SUPPORT_API_URL=${VITE_SUPPORT_API_URL}
ENV VITE_SIGNALR_URL=${VITE_SIGNALR_URL}
RUN npm run build

FROM nginx:alpine AS final
COPY --from=build /app/dist /usr/share/nginx/html
COPY nginx.conf /etc/nginx/conf.d/default.conf

EXPOSE 80
HEALTHCHECK --interval=10s --timeout=3s --start-period=10s --retries=6 \
    CMD wget -q -O /dev/null http://127.0.0.1/ || exit 1
