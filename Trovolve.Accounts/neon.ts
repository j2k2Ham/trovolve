import { defineConfig } from "@neon/config/v1";

/** The settings the stores and Apple's sign-in need, each passed on only once it is there: an empty one would put out one already set. */
const settings = Object.fromEntries(
  ["APPLE_APP_NUMBER", "GOOGLE_PLAY_KEY", "GOOGLE_NOTICES_AUDIENCE", "GOOGLE_NOTICES_SENDER", "APPLE_SIGN_IN_KEY", "APPLE_SIGN_IN_KEY_ID", "APPLE_TEAM_ID"].flatMap((name) => (process.env[name] ? [[name, { value: process.env[name], required: true }]] : [])),
);

export default defineConfig({
  // Declare your Neon services here
  auth: true,
  functions: {
    hello: { name: "Hello World", source: "./hello.ts" },
    accounts: {
      name: "Accounts",
      source: "./src/index.ts",
      env: {
        RESEND_API_KEY: { value: process.env.RESEND_API_KEY, required: true },
        ...settings,
        EMAIL_FROM: "Trovolve <signin@trovolve.com>",
      },
    },
  },
  // Branch policy: per-branch tuning
  branch: (branch) => {
    if (branch.isDefault) {
      // Default branch: no overrides, uses project defaults
      return {};
    }
    // Development is kept: only branches made for one piece of work go by themselves.
    if (branch.name === "development") return {};
    if (!branch.exists) {
      // New non-default branches: auto-expire
      // Run `neon checkout <name>` to create a new branch with these settings
      return { ttl: "7d" };
    }
    // Existing branch: no changes
    return {};
  },
});
