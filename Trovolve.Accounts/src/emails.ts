/** One email, ready to send. */
export interface Email {
  to: string;
  subject: string;
  text: string;
}

const IGNORE = "If you did not ask for this, you can ignore this email. Nobody can sign in without it.";

/** The email carrying a code, worded for what the code is for. */
export function codeEmail(to: string, type: string, code: string): Email {
  const [subject, line] =
    type === "forget-password"
      ? ["Your Trovolve password code", "Type this code in Trovolve to choose a new password:"]
      : type === "email-verification"
        ? ["Confirm your email for Trovolve", "Type this code in Trovolve to confirm your email address:"]
        : ["Your Trovolve sign-in code", "Type this code in Trovolve to sign in:"];
  return { to, subject, text: `${line}\n\n${code}\n\nIt works once, for 5 minutes.\n\n${IGNORE}` };
}

/** Sent in place of a sign-in code to an account that has a password. */
export function usesPasswordEmail(to: string): Email {
  return {
    to,
    subject: "Your Trovolve account uses a password",
    text:
      "Someone, probably you, asked for a code to sign in to Trovolve. Your account has a password, so it does not use codes.\n\n" +
      "Sign in with your email and password instead. If you have forgotten it, choose Forgot password in Trovolve.\n\n" +
      "If this was not you, you can ignore this email. Nobody was signed in.",
  };
}
