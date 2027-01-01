# The stores' privacy answers

What to answer in App Store Connect (**App Privacy**) and the Play Console (**App content › Data safety**). They hold once accounts ship ([#190](https://github.com/j2k2Ham/trovolve/issues/190)), and must agree with the privacy policy (`site/pages/privacy-policy.md`) and, for Apple, with `Trovolve.iOS/PrivacyInfo.xcprivacy`. Read against both stores' own pages on 2026-12-24; check the questions again when filling them in.

Not collected, in either store's sense: photos and videos, their places, searches, and the backups a person sends to their own computer, cloud storage or server. None of them reaches us.

## App Store Connect

**Do you or your third-party partners collect data from this app?** Yes.

| Data type | Used for | Linked to the person | Used for tracking |
|---|---|---|---|
| Contact Info › Name | App Functionality | Yes | No |
| Contact Info › Email Address | App Functionality | Yes | No |
| Identifiers › User ID | App Functionality | Yes | No |
| Identifiers › Device ID | App Functionality | Yes | No |
| Purchases › Purchase History | App Functionality | Yes | No |

- Name only comes from Apple or Google, when the person signs in with one of them.
- Device ID is the identifier Trovolve makes for each device that signs in, kept with its name and kind, and the key our server gives it; not Apple's advertising identifier.
- Payment details are not declared: the App Store takes the payment, and we never see them.
- Everything else: not collected.

**App Review notes:** say why buying needs an account (the plan follows the person to their other devices, computers among them), that the free plan works without one, and where **Delete account** is. Say too that pairing a signed-in phone with the person's own computer signs that computer in to the same account, and that it can be removed under the account's devices. Give a test account. Guideline 5.1.1(v) says that an app may not require personal information except where it bears directly on what the app does, so expect the question.

## Google Play

| Question | Answer |
|---|---|
| Does your app collect or share any of the required user data types? | Yes |
| Is all of the user data collected by your app encrypted in transit? | Yes |
| Ways to make an account | Username and password; OAuth; other (an emailed code) |
| A web address for deleting an account | **Needed:** a page on trovolve.com that says how. The FAQ's *How do I delete my account?* can serve once the site is up |

| Data type | Collected | Shared | Required or optional | Purposes |
|---|---|---|---|---|
| Personal info › Name | Yes | No | Optional | Account management |
| Personal info › Email address | Yes | No | Optional | App functionality, Account management |
| Personal info › User IDs | Yes | No | Optional | App functionality, Account management |
| Financial info › Purchase history | Yes | No | Optional | App functionality |
| Device or other IDs | Yes | No | Required | App functionality, Analytics |
| App info and performance › Diagnostics | Yes | No | Required | Analytics |

- Optional, because the free plan needs no account.
- Neon and Resend handle data for us as service providers, which Google does not count as sharing.
- The last two are required because of Google's ML Kit, which recognises what is in photos: it sends Google device and app information, identifiers of the installation, and how well it worked, for diagnostics and usage analytics, account or not. Google lists it at https://developers.google.com/ml-kit/android-data-disclosure.
