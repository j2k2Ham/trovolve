import { defineConfig } from "@neon/config/v1";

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
