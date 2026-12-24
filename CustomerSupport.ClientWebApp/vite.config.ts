import { defineConfig, loadEnv } from "vite";

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, ".", "");
  const rewritePrefix = (prefix: string) => (path: string) =>
    path.replace(new RegExp(`^${prefix}`), "") || "/";

  return {
    server: {
      proxy: {
        "/api": {
          target: env.SUPPORT_API_PROXY_TARGET || "http://localhost:5000",
          changeOrigin: true,
          rewrite: rewritePrefix("/api"),
        },
        "/notifications": {
          target: env.NOTIFICATION_SERVICE_PROXY_TARGET || "http://localhost:5001",
          changeOrigin: true,
          ws: true,
          rewrite: rewritePrefix("/notifications"),
        },
      },
    },
  };
});
