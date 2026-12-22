# syntax=docker/dockerfile:1

# --- build stage ---
FROM node:20-alpine AS build
WORKDIR /app

COPY package.json package-lock.json ./
RUN npm ci

COPY . .
ARG VITE_SINGLE_USER=true
ARG VITE_SINGLE_USER_USERNAME=awaqwq233
ARG VITE_LOCAL_ACCESS=false
ARG VITE_AUTH_URL=https://auth.shenxianovo.com
ARG VITE_AUTH_CLIENT_ID=heartbeat-web
ENV VITE_SINGLE_USER=$VITE_SINGLE_USER \
    VITE_SINGLE_USER_USERNAME=$VITE_SINGLE_USER_USERNAME \
    VITE_LOCAL_ACCESS=$VITE_LOCAL_ACCESS \
    VITE_AUTH_URL=$VITE_AUTH_URL \
    VITE_AUTH_CLIENT_ID=$VITE_AUTH_CLIENT_ID
RUN npm run build

# --- runtime stage ---
FROM nginx:alpine AS runtime

COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html

EXPOSE 8080
