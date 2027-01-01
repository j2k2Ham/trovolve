# Trovolve's plans in the App Store and Google Play

How the four plans are made in both stores, and how each store is joined to the accounts server ([#204](https://github.com/j2k2Ham/trovolve/issues/204)). Only the owner of the two store accounts can do it. Read against the stores' own pages on 2027-01-01; a label may have changed since.

**What was tried:** building and signing the bundle, and reading Google's key from a settings file. **The Google Cloud commands have not been run**, nor anything in either store, as each makes something real. The commands are for PowerShell 7 (`pwsh`), from the repository's folder unless it says otherwise.

Nothing here goes on sale by itself: the plans can be bought by test accounts only, until the apps are released.

## The four plans

The ids are in the apps and the server already, letter for letter. **Neither store lets an id be changed, and Google never lets one be used again.**

| Product id | Name | Lasts | Price (US) | Free trial |
|---|---|---|---|---|
| `trovolve.pro.yearly` | Pro yearly | 1 year | $29.99 | 7 days, new customers |
| `trovolve.pro.monthly` | Pro monthly | 1 month | $2.99 | None |
| `trovolve.family.yearly` | Family yearly | 1 year | $39.99 | None |
| `trovolve.family.monthly` | Family monthly | 1 month | $3.99 | None |

- The prices are `product.json`'s, which the apps show only until the store says its own. A change goes in both stores, there and in this table.
- **No other plan may have a trial or an offer.** The Android app buys whatever offer a plan has, without saying so, and the screens promise a trial on Pro yearly alone.

## The App Store

In [App Store Connect](https://appstoreconnect.apple.com).

1. **Business › Agreements:** the **Paid Apps** agreement, with the bank and tax forms. Only the Account Holder can sign. Do it first: Apple's pages do not say whether test purchases work without it.
2. **Apps › Trovolve › Subscriptions:** make one group, **Trovolve**. All four plans go in it, so that a person has one at a time and can change between them.
3. Make each plan with its id, length and price from the table, a name and a description.
4. **Edit Order:** both Family plans at level 1, both Pro plans at level 2. Level 1 is the one that gives most.
5. **Pro yearly › Subscription Prices › Set up Introductory Offer:** **Free**, 1 week, every country, no end date.
6. **Leave Family Sharing off.** Once on it can never be turned off, and Family is not built ([#151](https://github.com/j2k2Ham/trovolve/issues/151)).
7. **App Information › General Information › Apple ID:** the app's number, not an email address. It is `APPLE_APP_NUMBER`.
8. **App Information › App Store Server Notifications › Sandbox Server URL:** `<development's address>/stores/apple`, **Version 2**. TestFlight's purchases are sandbox ones, so they arrive here. Leave **Production Server URL** empty until production is ready ([#206](https://github.com/j2k2Ham/trovolve/issues/206)).

The first subscriptions go to Apple's review together with a version of the app. Do not send them yet.

## Google Play

### 1. The account and the app

In the [Play Console](https://play.google.com/console).

- **An organization account** needs a D-U-N-S number, which is free and can take 30 days.
- **A new personal account** must be verified from a real Android phone (Android 10 or later), and before release the app must be tried by 12 testers for 14 days running.
- Make the app **Trovolve**, then set up payments (a merchant account).

### 2. A first build, which Google asks for before it lets a plan be made

The key that signs uploads is made once. Keep it and its password outside the repository, with a copy somewhere safe.

```powershell
$env:DOTNET_ROOT = "$env:LOCALAPPDATA\Microsoft\dotnet"; $env:PATH = "$env:DOTNET_ROOT;$env:PATH"
$java = "C:\Program Files\Android\openjdk\jdk-21.0.8"
$key = "$HOME\trovolve-keys\upload.jks"; New-Item -ItemType Directory -Force (Split-Path $key)
$env:UPLOAD_PASS = Read-Host -MaskInput "Password for the upload key"

& "$java\bin\keytool" -genkeypair -keystore $key -storetype PKCS12 -alias upload -keyalg RSA -keysize 4096 -validity 10000 -dname "CN=Lost Creek Forge\, LLC" -storepass:env UPLOAD_PASS   # once only

dotnet publish Trovolve.Android -c Release -nodeReuse:false "-p:TrovolvePage=<the page's out folder>" `
  "-p:AndroidSdkDirectory=$env:LOCALAPPDATA\Android\sdk" "-p:JavaSdkDirectory=$java" -p:AndroidPackageFormat=aab `
  -p:AndroidKeyStore=true "-p:AndroidSigningKeyStore=$key" -p:AndroidSigningKeyAlias=upload `
  -p:AndroidSigningStorePass=env:UPLOAD_PASS -p:AndroidSigningKeyPass=env:UPLOAD_PASS
```

- The page is built as for any phone app (`trovolve-phone-apps`, *Building and checking*), **never with `.env.local`**.
- To try buying ([#205](https://github.com/j2k2Ham/trovolve/issues/205)), the build must also name the accounts servers: `-p:TrovolveAccountsAuthUrl=… -p:TrovolveAccountsServerUrl=…`.
- The bundle is `Trovolve.Android/bin/Release/net11.0-android/publish/com.lostcreekforge.trovolve-Signed.aab`. Upload it to **Test and release › Testing › Internal testing**.
- Its number is how many commits it was built from. Google refuses one it has had before.

### 3. The plans

**Monetize with Play › Products › Subscriptions › Create subscription**, for each id in the table.

- **One base plan each:** auto-renewing, `yearly` or `monthly`, at its price, then **Activate**. The app reads the price of the first it finds, so never two.
- **On `trovolve.pro.yearly` alone, an offer:** **New customer acquisition**, **Never had any subscription**, one phase, **Free trial**, 7 days, then **Activate**.

### 4. Google Cloud, for the notices and for asking about a purchase

A project of its own, **not** the one Firebase Test Lab uses: GitHub may act in that one, and could then read purchases.

```powershell
$gcloud = "$env:LOCALAPPDATA\google-cloud-sdk\bin\gcloud.cmd"
$project = "trovolve-play"                                  # must be free in all of Google Cloud
$server = "<development's address>"                         # https://…, with no / at the end
$sender = "play-notices@$project.iam.gserviceaccount.com"
$reader = "play-purchases@$project.iam.gserviceaccount.com"

& $gcloud projects create $project --name=Trovolve
& $gcloud services enable pubsub.googleapis.com androidpublisher.googleapis.com iam.googleapis.com --project $project
& $gcloud iam service-accounts create play-notices --project $project --display-name "Sends Google Play's notices to the accounts server"
& $gcloud iam service-accounts create play-purchases --project $project --display-name "Asks Google Play about a purchase"

# Google Play writes to the topic, and Pub/Sub signs what it sends on as play-notices.
& $gcloud pubsub topics create play-notices --project $project
& $gcloud pubsub topics add-iam-policy-binding play-notices --project $project --member "serviceAccount:google-play-developer-notifications@system.gserviceaccount.com" --role roles/pubsub.publisher
$number = & $gcloud projects describe $project --format "value(projectNumber)"
& $gcloud iam service-accounts add-iam-policy-binding $sender --project $project --member "serviceAccount:service-$number@gcp-sa-pubsub.iam.gserviceaccount.com" --role roles/iam.serviceAccountTokenCreator
& $gcloud pubsub subscriptions create play-notices-development --project $project --topic play-notices --expiration-period never `
  --push-endpoint "$server/stores/google" --push-auth-service-account $sender --push-auth-token-audience trovolve-development

# The key the server asks Google Play with. It is a secret.
& $gcloud iam service-accounts keys create "$HOME\trovolve-keys\play-purchases.json" --iam-account $reader --project $project
```

`--expiration-period never` matters: otherwise Google deletes the subscription after 31 days with no notice sent.

Then in the Play Console:

1. **Users and permissions › Invite new users:** the address in `$reader`, for Trovolve, with **View financial data, orders, and cancellation survey responses** and **Manage orders and subscriptions**.
2. **Monetize with Play › Monetization setup › Real-time developer notifications:** enable them, topic `projects/<project>/topics/play-notices`, with the name `$project` has, **Subscriptions and voided purchases only**, and save. Leave **Send test notification** for after the server has its settings.

## Giving the settings to the server

They go in `Trovolve.Accounts/.env.local`, which git ignores. **It must already hold `RESEND_API_KEY`, and the folder be linked to `development`:** a deploy fails without either (`neon link --branch development` links it). On 2027-01-01 Jamie's Windows PC had no such file.

```powershell
cd Trovolve.Accounts
$sender = "play-notices@trovolve-play.iam.gserviceaccount.com"   # the project's own name, if it is another
if (-not (Select-String -Quiet '^RESEND_API_KEY=' .env.local)) { throw "Put RESEND_API_KEY in .env.local first." }
$json = Get-Content -Raw "$HOME\trovolve-keys\play-purchases.json" | ConvertFrom-Json | ConvertTo-Json -Compress
Add-Content .env.local "`nAPPLE_APP_NUMBER=<the app's number>`nGOOGLE_PLAY_KEY='$json'`nGOOGLE_NOTICES_AUDIENCE=trovolve-development`nGOOGLE_NOTICES_SENDER=$sender"
neon deploy --branch development --env .env.local
```

The single quotes around the key are needed. Google's three are used only when all three are there. Once it works, delete `play-purchases.json`.

## Seeing that it works

- **Google:** **Send test notification**. The server's log says `google notice other: nobody's`, as a test is about no purchase. No such line within a minute means that it was refused, which is not logged: look at the audience and the sender first.
- **Apple:** the first purchase in TestFlight, by somebody signed in to a Trovolve account. The log says `apple notice SUBSCRIBED: kept`. It needs an iPhone build that names the accounts servers, as Android's does above: **`iphone.yml`'s TestFlight builds name none**, so their purchases belong to no account and say `nobody's`. That is for #205.
- **The prices:** on a phone, Subscription shows the store's own in place of `product.json`'s.
