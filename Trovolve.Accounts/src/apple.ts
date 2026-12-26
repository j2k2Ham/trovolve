import { Environment, SignedDataVerifier, VerificationException, VerificationStatus } from "@apple/app-store-server-library";
import { isSold, type Notice, type Purchase } from "./plans.ts";

/** What of Apple's own library is used: each throws unless Apple itself signed what it is given, for this app. */
export type AppleVerifier = Pick<SignedDataVerifier, "verifyAndDecodeTransaction" | "verifyAndDecodeRenewalInfo" | "verifyAndDecodeNotification">;

/** The App Store, as this server asks it. */
export interface AppleStore {
  /** The purchase an iPhone's signed transaction proves, with its signed renewal when it has one; null when they prove none of Trovolve's. */
  purchase(transaction: string, renewal?: string): Promise<Purchase | null>;
  /** A notice Apple sent; null when it did not. */
  notice(signed: string): Promise<Notice | null>;
}

/** The iPhone app's id. */
const APP = "com.lostcreekforge.trovolve";

/** Apple Root CA - G3, which signs for the App Store, from https://www.apple.com/certificateauthority/. */
const ROOT = Buffer.from(
  "MIICQzCCAcmgAwIBAgIILcX8iNLFS5UwCgYIKoZIzj0EAwMwZzEbMBkGA1UEAwwSQXBwbGUgUm9vdCBDQSAtIEczMSYwJAYDVQQLDB1BcHBsZSBDZXJ0aWZpY2F0aW9uIEF1dGhvcml0eTETMBEGA1UECgwKQXBwbGUgSW5jLjELMAkGA1UEBhMCVVMwHhcNMTQwNDMwMTgxOTA2WhcNMzkwNDMwMTgxOTA2WjBnMRswGQYDVQQDDBJBcHBsZSBSb290IENBIC0gRzMxJjAkBgNVBAsMHUFwcGxlIENlcnRpZmljYXRpb24gQXV0aG9yaXR5MRMwEQYDVQQKDApBcHBsZSBJbmMuMQswCQYDVQQGEwJVUzB2MBAGByqGSM49AgEGBSuBBAAiA2IABJjpLz1AcqTtkyJygRMc3RCV8cWjTnHcFBbZDuWmBSp3ZHtfTjjTuxxEtX/1H7YyYl3J6YRbTzBPEVoA/VhYDKX1DyxNB0cTddqXl5dvMVztK517IDvYuVTZXpmkOlEKMaNCMEAwHQYDVR0OBBYEFLuw3qFYM4iapIqZ3r6966/ayySrMA8GA1UdEwEB/wQFMAMBAf8wDgYDVR0PAQH/BAQDAgEGMAoGCCqGSM49BAMDA2gAMGUCMQCD6cHEFl4aXTQY2e3v9GwOAEZLuN+yRhHFD/3meoyhpmvOwgPUnPWTxnS4at+qIxUCMG1mihDK1A3UT82NQz60imOlM27jbdoXt2QfyFMm+YhidDkLF1vLUagM6BgD56KyKA==",
  "base64",
);

/**
 * Apple's library for this app: for test purchases, which TestFlight and Apple's own review make too, and for real ones
 * once the app has its number in App Store Connect.
 */
export function appleVerifiers(appNumber: string | undefined): AppleVerifier[] {
  const sandbox = new SignedDataVerifier([ROOT], true, Environment.SANDBOX, APP);
  return appNumber ? [new SignedDataVerifier([ROOT], true, Environment.PRODUCTION, APP, Number(appNumber)), sandbox] : [sandbox];
}

/** The App Store through Apple's own library, which holds everything it reads to Apple's signature. */
export function appleStore(verifiers: readonly AppleVerifier[]): AppleStore {
  /** Asks each verifier in turn; null when none takes it. Apple out of reach is an error, so that it is asked again. */
  async function verified<T>(read: (verifier: AppleVerifier) => Promise<T>): Promise<[T, AppleVerifier] | null> {
    for (const verifier of verifiers) {
      try {
        return [await read(verifier), verifier];
      } catch (error) {
        if (!(error instanceof VerificationException) || error.status === VerificationStatus.RETRYABLE_VERIFICATION_FAILURE) throw error;
      }
    }
    return null;
  }

  async function purchase(transaction: string, renewal?: string): Promise<Purchase | null> {
    const found = await verified((verifier) => verifier.verifyAndDecodeTransaction(transaction));
    if (!found) return null;
    const [bought, verifier] = found;
    if (!isSold(bought.productId) || !bought.originalTransactionId || !bought.expiresDate || !bought.purchaseDate || !bought.signedDate) return null;

    const next = renewal === undefined ? null : ((await verified((_) => verifier.verifyAndDecodeRenewalInfo(renewal)))?.[0] ?? null);
    const its = next?.originalTransactionId === bought.originalTransactionId ? next : null;
    // Refunded, or taken back from a family: over from then on.
    const until = bought.revocationDate ?? Math.max(bought.expiresDate, its?.gracePeriodExpiresDate ?? 0);
    return {
      store: "apple",
      id: bought.originalTransactionId,
      accountId: bought.appAccountToken,
      product: bought.productId,
      started: new Date(bought.purchaseDate),
      until: new Date(until),
      trial: bought.offerDiscountType === "FREE_TRIAL",
      renews: bought.revocationDate ? false : its?.autoRenewStatus === undefined ? undefined : its.autoRenewStatus === 1,
      test: bought.environment !== Environment.PRODUCTION,
      said: new Date(Math.max(bought.signedDate, its?.signedDate ?? 0)),
    };
  }

  return {
    purchase,
    async notice(signed) {
      const said = (await verified((verifier) => verifier.verifyAndDecodeNotification(signed)))?.[0];
      if (!said?.notificationUUID) return null;
      const { signedTransactionInfo: transaction, signedRenewalInfo: renewal } = said.data ?? {};
      return { store: "apple", id: said.notificationUUID, kind: String(said.notificationType), purchase: transaction ? await purchase(transaction, renewal) : null };
    },
  };
}
