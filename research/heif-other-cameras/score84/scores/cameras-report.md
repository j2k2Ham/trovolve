# Issue #84: other phones' and cameras' HEIF

68 files; routes: android-30-adr, android-30-conv, android-30-mc, android-34-adr, android-34-conv, android-34-mc, android-36-adr, android-36-conv, android-36-mc, android-37.0-adr, android-37.0-conv, android-37.0-mc, imageio, magick, magick-mac, mfcap, mfown, wic, wicown, windows-adr.

## Shapes

| File | Shape | ADR 0003's reader |
|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | heix,mif1; grid 5712x4284 of 12x9 tiles 512x512; profile 2 4:2:0 10-bit; colour on primary none, on tiles nclx 9/18/9 full; 110 items | no: 10-bit |
| cameras/IMG_3043.g420s.heic | heix,mif1; grid 5712x4284 of 12x9 tiles 512x512; profile 2 4:2:0 10-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 110 items | no: 10-bit |
| cameras/IMG_3043.g420s8.heic | heic,mif1; grid 5712x4284 of 12x9 tiles 512x512; profile 3 4:2:0 8-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 110 items | takes it |
| cameras/IMG_3043.g422hlg-t.heic | heix,mif1; grid 5712x4284 of 12x9 tiles 512x512; profile 4 4:2:2 10-bit; colour on primary none, on tiles nclx 9/18/9 full; 110 items | no: 10-bit |
| cameras/IMG_3043.g422pq-t.heic | heix,mif1; grid 5712x4284 of 12x9 tiles 512x512; profile 4 4:2:2 10-bit; colour on primary none, on tiles nclx 9/16/9 full; 110 items | no: 10-bit |
| cameras/IMG_3043.g422s-t.heic | heix,mif1; grid 5712x4284 of 12x9 tiles 512x512; profile 4 4:2:2 10-bit; colour on primary none, on tiles nclx 1/13/5 full; 110 items | no: 10-bit |
| cameras/IMG_3043.g422s.heic | heix,mif1; grid 5712x4284 of 12x9 tiles 512x512; profile 4 4:2:2 10-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 110 items | no: 10-bit |
| cameras/IMG_3043.g444s.heic | heix,mif1; grid 5712x4284 of 12x9 tiles 512x512; profile 4 4:4:4 10-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 110 items | no: 10-bit |
| cameras/IMG_3043.i420s.heic | heix,mif1; hvc1 3072x2304; profile 2 4:2:0 10-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3043.i420s8-big.heic | heic,mif1; hvc1 5712x4284; profile 3 4:2:0 8-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3043.i420s8.heic | heic,mif1; hvc1 3072x2304; profile 3 4:2:0 8-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3043.i422s.heic | heix,mif1; hvc1 3072x2304; profile 4 4:2:2 10-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3043.i444s.heic | heix,mif1; hvc1 3072x2304; profile 4 4:4:4 10-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3043.w420s8.heic | heic,mif1; grid 5712x4284 of 1x2 tiles 5712x2142; profile 3 4:2:0 8-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 4 items | takes it |
| cameras/IMG_3043.w422s-t.heic | heix,mif1; grid 5712x4284 of 1x2 tiles 5712x2142; profile 4 4:2:2 10-bit; colour on primary none, on tiles nclx 1/13/5 full; 4 items | no: 10-bit |
| cameras/IMG_3044.g420hlg-t.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 2 4:2:0 10-bit; colour on primary none, on tiles nclx 9/18/9 full; 110 items | no: 10-bit |
| cameras/IMG_3044.g420s.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 2 4:2:0 10-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 110 items | no: 10-bit |
| cameras/IMG_3044.g420s8.heic | heic,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 3 4:2:0 8-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 110 items | takes it |
| cameras/IMG_3044.g422hlg-t.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 4 4:2:2 10-bit; colour on primary none, on tiles nclx 9/18/9 full; 110 items | no: 10-bit |
| cameras/IMG_3044.g422pq-t.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 4 4:2:2 10-bit; colour on primary none, on tiles nclx 9/16/9 full; 110 items | no: 10-bit |
| cameras/IMG_3044.g422s-t.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 4 4:2:2 10-bit; colour on primary none, on tiles nclx 1/13/5 full; 110 items | no: 10-bit |
| cameras/IMG_3044.g422s.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 4 4:2:2 10-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 110 items | no: 10-bit |
| cameras/IMG_3044.g444s.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 4 4:4:4 10-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 110 items | no: 10-bit |
| cameras/IMG_3044.i420s.heic | heix,mif1; hvc1 2304x3072; profile 2 4:2:0 10-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3044.i420s8-big.heic | heic,mif1; hvc1 4284x5712; profile 3 4:2:0 8-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3044.i420s8.heic | heic,mif1; hvc1 2304x3072; profile 3 4:2:0 8-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3044.i422s.heic | heix,mif1; hvc1 2304x3072; profile 4 4:2:2 10-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3044.i444s.heic | heix,mif1; hvc1 2304x3072; profile 4 4:4:4 10-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3044.w420s8.heic | heic,mif1; grid 4284x5712 of 1x2 tiles 4284x2856; profile 3 4:2:0 8-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 4 items | takes it |
| cameras/IMG_3044.w422s-t.heic | heix,mif1; grid 4284x5712 of 1x2 tiles 4284x2856; profile 4 4:2:2 10-bit; colour on primary none, on tiles nclx 1/13/5 full; 4 items | no: 10-bit |
| cameras/IMG_3049.g420hlg-t.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 2 4:2:0 10-bit; colour on primary none, on tiles nclx 9/18/9 full; 110 items | no: 10-bit |
| cameras/IMG_3049.g420s.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 2 4:2:0 10-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 110 items | no: 10-bit |
| cameras/IMG_3049.g420s8.heic | heic,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 3 4:2:0 8-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 110 items | takes it |
| cameras/IMG_3049.g422hlg-t.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 4 4:2:2 10-bit; colour on primary none, on tiles nclx 9/18/9 full; 110 items | no: 10-bit |
| cameras/IMG_3049.g422pq-t.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 4 4:2:2 10-bit; colour on primary none, on tiles nclx 9/16/9 full; 110 items | no: 10-bit |
| cameras/IMG_3049.g422s-t.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 4 4:2:2 10-bit; colour on primary none, on tiles nclx 1/13/5 full; 110 items | no: 10-bit |
| cameras/IMG_3049.g422s.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 4 4:2:2 10-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 110 items | no: 10-bit |
| cameras/IMG_3049.g444s.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 4 4:4:4 10-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 110 items | no: 10-bit |
| cameras/IMG_3049.i420s.heic | heix,mif1; hvc1 2304x3072; profile 2 4:2:0 10-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3049.i420s8.heic | heic,mif1; hvc1 2304x3072; profile 3 4:2:0 8-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3049.i422s.heic | heix,mif1; hvc1 2304x3072; profile 4 4:2:2 10-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3049.i444s.heic | heix,mif1; hvc1 2304x3072; profile 4 4:4:4 10-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3137.g420hlg-t.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 2 4:2:0 10-bit; colour on primary none, on tiles nclx 9/18/9 full; 110 items | no: 10-bit |
| cameras/IMG_3137.g420s.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 2 4:2:0 10-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 110 items | no: 10-bit |
| cameras/IMG_3137.g420s8.heic | heic,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 3 4:2:0 8-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 110 items | takes it |
| cameras/IMG_3137.g422hlg-t.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 4 4:2:2 10-bit; colour on primary none, on tiles nclx 9/18/9 full; 110 items | no: 10-bit |
| cameras/IMG_3137.g422pq-t.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 4 4:2:2 10-bit; colour on primary none, on tiles nclx 9/16/9 full; 110 items | no: 10-bit |
| cameras/IMG_3137.g422s-t.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 4 4:2:2 10-bit; colour on primary none, on tiles nclx 1/13/5 full; 110 items | no: 10-bit |
| cameras/IMG_3137.g422s.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 4 4:2:2 10-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 110 items | no: 10-bit |
| cameras/IMG_3137.g444s.heic | heix,mif1; grid 4284x5712 of 9x12 tiles 512x512; profile 4 4:4:4 10-bit; colour on primary nclx 1/13/5 full, on tiles nclx 1/13/5 full; 110 items | no: 10-bit |
| cameras/IMG_3137.i420s.heic | heix,mif1; hvc1 2304x3072; profile 2 4:2:0 10-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3137.i420s8.heic | heic,mif1; hvc1 2304x3072; profile 3 4:2:0 8-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3137.i422s.heic | heix,mif1; hvc1 2304x3072; profile 4 4:2:2 10-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| cameras/IMG_3137.i444s.heic | heix,mif1; hvc1 2304x3072; profile 4 4:4:4 10-bit; colour on primary nclx 1/13/5 full, on tiles (single); 2 items | no: single image |
| samples/cts-heifimage_10bit.heic | heic,mif1; grid 4096x3072 of 8x6 tiles 512x512; profile 2 4:2:0 10-bit; colour on primary none, on tiles prof; 50 items | no: 10-bit |
| samples/cts-heifwriter_input.heic | heic,mif1; grid 1920x1080 of 4x3 tiles 512x512; profile 1 4:2:0 8-bit; colour on primary none, on tiles none; 52 items | takes it |
| samples/mpeg-C002.heic | mif1,heic; hvc1 1280x720; profile 1 4:2:0 8-bit; colour on primary none, on tiles (single); 1 items | no: single image |
| samples/mpeg-C005.heic | mif1,heic; hvc1 128x72; profile 1 4:2:0 8-bit; colour on primary none, on tiles (single); 2 items | no: single image |
| samples/mpeg-C006.heic | mif1,heic; hvc1 1280x720; profile 1 4:2:0 8-bit; colour on primary none, on tiles (single); other aux 1; 2 items | no: single image |
| samples/mpeg-C007.heic | mif1,heic; grid 2560x1440 of 2x2 tiles 1280x720; profile 1 4:2:0 8-bit; colour on primary none, on tiles none; 5 items | takes it |
| samples/mpeg-C008.heic | mif1,heic; iden 1280x720; profile -1 ? -1-bit; colour on primary none, on tiles (single); irot 90; 3 items | no: primary is iden |
| samples/mpeg-C013.heic | mif1,heic; hvc1 1280x720; profile 1 4:2:0 8-bit; colour on primary none, on tiles (single); clap; 2 items | no: single image |
| samples/mpeg-C014.heic | mif1,heic; iden 1280x720; profile -1 ? -1-bit; colour on primary none, on tiles (single); clap; irot 90; 4 items | no: primary is iden |
| samples/mpeg-C016.heic | mif1,heic; hvc1 1280x720; profile 1 4:2:0 8-bit; colour on primary none, on tiles (single); 2 items | no: single image |
| samples/mpeg-C022.heic | mif1,heic; grid 1440x960 of 2x2 tiles 1280x720; profile 1 4:2:0 8-bit; colour on primary none, on tiles none; 5 items | takes it |
| samples/mpeg-C023.heic | mif1,heic; hvc1 1280x720; profile 1 4:2:0 8-bit; colour on primary none, on tiles (single); 9 items | no: single image |
| samples/mpeg-C024.heic | mif1,heic; hvc1 1280x720; profile 1 4:2:0 8-bit; colour on primary none, on tiles (single); 2 items | no: single image |
| samples/samsung_hdr.heic | heic,mif1,tmap; grid 4000x3000 of 8x6 tiles 512x512; profile 3 4:2:0 8-bit; colour on primary prof, on tiles prof; irot 270; other aux 1; 59 items | takes it |

## Decoded, by route

Each cell: the size, or **no**. Columns of the summary are routes; rows the kinds of file.

| Kind | android-30-adr | android-30-conv | android-30-mc | android-34-adr | android-34-conv | android-34-mc | android-36-adr | android-36-conv | android-36-mc | android-37.0-adr | android-37.0-conv | android-37.0-mc | imageio | magick | magick-mac | mfcap | mfown | wic | wicown | windows-adr |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| g420hlg-t | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 4/4 (2.48) | 4/4 | 4/4 (0.00) | 4/4 (0.12) | 4/4 (0.83) | 4/4 (3.13) | 4/4 (3.13) | 4/4 (3.13) |
| g420s | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 4/4 (0.14) | 4/4 | 4/4 (0.00) | 4/4 (0.15) | 4/4 (0.26) | 4/4 (0.29) | 4/4 (0.29) | 4/4 (0.29) |
| g420s8 | 4/4 (0.02) | 4/4 (1.34) | 4/4 (0.02) | 4/4 (0.02) | 4/4 (0.10) | 4/4 (0.02) | 4/4 (0.02) | 4/4 (0.10) | 4/4 (0.02) | 4/4 (0.02) | 3/4 (0.05) | 4/4 (0.02) | 4/4 (0.05) | 4/4 | 4/4 (0.00) | 4/4 (0.02) | 4/4 (0.02) | 4/4 (0.25) | 4/4 (0.25) | 4/4 (0.02) |
| g422hlg-t | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 4/4 (2.48) | 4/4 | 4/4 (0.00) | 4/4 (0.13) | 0/4 | 4/4 (3.13) | 4/4 (3.13) | 4/4 (3.13) |
| g422pq-t | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 4/4 (5.10) | 4/4 | 4/4 (0.00) | 4/4 (0.13) | 0/4 | 4/4 (6.89) | 4/4 (6.89) | 4/4 (6.89) |
| g422s-t | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 4/4 (0.14) | 4/4 | 4/4 (0.00) | 4/4 (0.15) | 0/4 | 4/4 (0.29) | 4/4 (0.29) | 4/4 (0.29) |
| g422s | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 4/4 (0.14) | 4/4 | 4/4 (0.00) | 4/4 (0.15) | 0/4 | 4/4 (0.29) | 4/4 (0.29) | 4/4 (0.29) |
| g444s | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 4/4 (0.14) | 4/4 | 4/4 (0.00) | 4/4 (0.15) | 0/4 | 4/4 (0.18) | 4/4 (0.18) | 4/4 (0.18) |
| i420s | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 4/4 (0.14) | 4/4 | 4/4 (0.00) | 4/4 (0.15) | 4/4 (0.26) | 4/4 (0.29) | 4/4 (0.29) | 4/4 (0.29) |
| i420s8-big | 0/2 | 0/2 | 2/2 (0.03) | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 2/2 (0.06) | 2/2 | 2/2 (0.00) | 2/2 (0.03) | 2/2 (0.03) | 2/2 (2.38) | 2/2 (2.38) | 2/2 (2.38) |
| i420s8 | 4/4 (1.33) | 4/4 (1.33) | 4/4 (0.03) | 4/4 (0.09) | 4/4 (0.09) | 4/4 (0.03) | 4/4 (0.09) | 4/4 (0.09) | 4/4 (0.03) | 4/4 (0.09) | 4/4 (0.09) | 4/4 (0.03) | 4/4 (0.05) | 4/4 | 4/4 (0.00) | 4/4 (0.03) | 4/4 (0.03) | 4/4 (2.38) | 4/4 (2.38) | 4/4 (2.38) |
| i422s | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 4/4 (0.14) | 4/4 | 4/4 (0.00) | 4/4 (0.15) | 0/4 | 4/4 (0.29) | 4/4 (0.29) | 4/4 (0.29) |
| i444s | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 0/4 | 4/4 (0.14) | 4/4 | 4/4 (0.00) | 4/4 (0.15) | 0/4 | 4/4 (0.18) | 4/4 (0.18) | 4/4 (0.18) |
| w420s8 | 2/2 (0.03) | 0/2 | 2/2 (0.03) | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 2/2 (0.06) | 2/2 | 2/2 (0.00) | 2/2 (0.03) | 2/2 (0.03) | 2/2 (0.23) | 2/2 (0.23) | 2/2 (0.03) |
| w422s-t | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 0/2 | 2/2 (0.14) | 2/2 | 2/2 (0.00) | 2/2 (0.15) | 0/2 | 2/2 (0.29) | 2/2 (0.29) | 2/2 (0.29) |
| cts-heifimage_10bit | 0/1 | 0/1 | 0/1 | 0/1 | 0/1 | 0/1 | 0/1 | 0/1 | 0/1 | 0/1 | 0/1 | 0/1 | 1/1 (0.15) | 1/1 | 1/1 (0.00) | 1/1 (0.15) | 1/1 (0.24) | 1/1 (0.37) | 1/1 (0.29) | 1/1 (0.29) |
| cts-heifwriter_input | 1/1 (0.38) | 1/1 (0.12) | 1/1 (0.38) | 1/1 (0.38) | 1/1 (0.13) | 1/1 (0.38) | 1/1 (0.38) | 1/1 (0.13) | 1/1 (0.38) | 1/1 (0.38) | 1/1 (0.13) | 1/1 (0.38) | 1/1 (13.66) | 1/1 | 1/1 (0.00) | 1/1 (0.38) | 1/1 (0.38) | 1/1 (1.22) | 1/1 (1.22) | 1/1 (0.38) |
| mpeg-C002 | 1/1 (0.29) | 1/1 (0.29) | 1/1 (0.26) | 1/1 (0.29) | 1/1 (0.29) | 1/1 (0.26) | 1/1 (0.29) | 1/1 (0.29) | 1/1 (0.26) | 1/1 (0.29) | 1/1 (0.29) | 1/1 (0.26) | 1/1 (0.51) | 1/1 | 1/1 (0.00) | 1/1 (0.26) | 1/1 (0.26) | 1/1 (0.52) | 1/1 (0.52) | 1/1 (0.52) |
| mpeg-C005 | 1/1 (0.28) | 1/1 (0.28) | 1/1 (0.40) | 1/1 (0.29) | 1/1 (0.29) | 1/1 (0.40) | 0/1 | 0/1 | 1/1 (0.40) | 0/1 | 0/1 | 1/1 (0.40) | 1/1 (1.15) | 1/1 | 1/1 (0.00) | 1/1 (0.40) | 1/1 (0.40) | 1/1 (0.60) | 1/1 (0.60) | 1/1 (0.60) |
| mpeg-C006 | 1/1 (0.29) | 1/1 (0.29) | 1/1 (0.26) | 1/1 (0.29) | 1/1 (0.29) | 1/1 (0.26) | 1/1 (0.29) | 1/1 (0.29) | 1/1 (0.26) | 1/1 (3.79) | 1/1 (3.79) | 1/1 (0.26) | 1/1 (44.62) | 1/1 | 1/1 (0.00) | 1/1 (0.26) | 1/1 (0.26) | 1/1 (0.52) | 1/1 (0.52) | 1/1 (0.52) |
| mpeg-C007 | 1/1 (0.25) | 1/1 (0.23) | 1/1 (0.25) | 1/1 (0.25) | 1/1 (0.23) | 1/1 (0.25) | 1/1 (0.25) | 1/1 (0.23) | 1/1 (0.25) | 1/1 (0.25) | 1/1 (0.23) | 1/1 (0.25) | 1/1 (0.49) | 1/1 | 1/1 (0.00) | 1/1 (0.25) | 1/1 (0.25) | 1/1 (0.21) | 1/1 (0.21) | 1/1 (0.25) |
| mpeg-C008 | 1/1 (70.46) | 1/1 (70.46) | 0/1 | 1/1 (70.46) | 1/1 (70.46) | 0/1 | 0/1 | 0/1 | 0/1 | 0/1 | 0/1 | 0/1 | 1/1 (70.69) | 1/1 | 1/1 (0.00) | 0/1 | 0/1 | 1/1 (0.53) | 1/1 (0.53) | 1/1 (0.53) |
| mpeg-C013 | 1/1 (79.72) | 1/1 (79.72) | 1/1 (74.48) | 1/1 (79.72) | 1/1 (79.72) | 1/1 (74.48) | 1/1 (0.31) | 1/1 (0.31) | 1/1 (74.48) | 1/1 (0.31) | 1/1 (0.31) | 1/1 (74.48) | 1/1 (0.51) | 1/1 | 1/1 (0.00) | 1/1 (74.48) | 1/1 (74.48) | 1/1 (0.60) | 1/1 (0.60) | 1/1 (0.60) |
| mpeg-C014 | 1/1 (80.07) | 1/1 (80.07) | 0/1 | 1/1 (80.06) | 1/1 (80.06) | 0/1 | 0/1 | 0/1 | 0/1 | 0/1 | 0/1 | 0/1 | 1/1 (80.33) | 1/1 | 1/1 (0.00) | 0/1 | 0/1 | 1/1 (0.60) | 1/1 (0.60) | 1/1 (0.60) |
| mpeg-C016 | 1/1 (0.29) | 1/1 (0.29) | 1/1 (0.26) | 1/1 (0.29) | 1/1 (0.29) | 1/1 (0.26) | 1/1 (0.29) | 1/1 (0.29) | 1/1 (0.26) | 1/1 (0.29) | 1/1 (0.29) | 1/1 (0.26) | 1/1 (0.51) | 1/1 | 1/1 (0.00) | 1/1 (0.26) | 1/1 (0.26) | 1/1 (0.52) | 1/1 (0.52) | 1/1 (0.52) |
| mpeg-C022 | 1/1 (0.27) | 1/1 (0.25) | 1/1 (0.27) | 1/1 (0.27) | 1/1 (0.25) | 1/1 (0.27) | 1/1 (0.27) | 1/1 (0.25) | 1/1 (0.27) | 1/1 (0.27) | 1/1 (0.25) | 1/1 (0.27) | 1/1 (0.45) | 1/1 | 1/1 (0.00) | 1/1 (0.27) | 1/1 (0.27) | 1/1 (0.20) | 1/1 (0.20) | 1/1 (0.27) |
| mpeg-C023 | 1/1 (0.23) | 1/1 (0.23) | 1/1 (0.26) | 1/1 (0.23) | 1/1 (0.23) | 1/1 (0.26) | 0/1 | 0/1 | 1/1 (0.26) | 1/1 (0.23) | 1/1 (0.23) | 1/1 (0.26) | 1/1 (0.50) | 1/1 | 1/1 (0.00) | 1/1 (0.26) | 1/1 (0.26) | 1/1 (0.49) | 1/1 (0.49) | 1/1 (0.49) |
| mpeg-C024 | 1/1 (0.29) | 1/1 (0.29) | 1/1 (0.26) | 1/1 (0.29) | 1/1 (0.29) | 1/1 (0.26) | 1/1 (0.29) | 1/1 (0.29) | 1/1 (0.26) | 1/1 (0.29) | 1/1 (0.29) | 1/1 (0.26) | 1/1 (0.51) | 1/1 | 1/1 (0.00) | 1/1 (0.26) | 1/1 (0.26) | 1/1 (0.52) | 1/1 (0.52) | 1/1 (0.52) |
| samsung_hdr | 1/1 (0.02) | 1/1 (0.13) | 1/1 (0.02) | 1/1 (0.02) | 1/1 (0.04) | 1/1 (0.02) | 1/1 (0.02) | 1/1 (0.04) | 1/1 (0.02) | 1/1 (0.02) | 1/1 (0.04) | 1/1 (0.02) | 1/1 (0.05) | 1/1 | 1/1 (0.00) | 1/1 (0.15) | 1/1 (0.02) | 1/1 (0.41) | 1/1 (0.31) | 1/1 (0.02) |

In brackets: the median affLuma against Magick.NET's reading of the same files.


## android-30-adr

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.031 | 0.052 | 1.000 | 0.139, duplicate (duplicate, 0.139) | 0.208, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 1.335 | 1.336 | 1.200 | 1.355, similar (duplicate, 0.125) **differs** | 1.348, similar (duplicate, 0.148) **differs** |
| cameras/IMG_3043.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w420s8.heic | 5712x4284 |  | 0.031 | 0.047 | 1.001 | 0.137, duplicate (duplicate, 0.138) | 0.209, duplicate (duplicate, 0.161) |
| cameras/IMG_3043.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.018 | 0.050 | 1.000 | 0.100, duplicate (duplicate, 0.107) | 0.182, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 1.337 | 1.335 | 1.263 | 1.368, similar (duplicate, 0.108) **differs** | 1.364, similar (duplicate, 0.124) **differs** |
| cameras/IMG_3044.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w420s8.heic | 4284x5712 |  | 0.021 | 0.050 | 1.000 | 0.101, duplicate (duplicate, 0.110) | 0.182, duplicate (duplicate, 0.115) |
| cameras/IMG_3044.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.021 | 0.046 | 1.000 | 0.147, duplicate (duplicate, 0.135) | 0.236, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 1.012 | 1.020 | 1.227 | 1.020, similar (duplicate, 0.129) **differs** | 1.077, similar (duplicate, 0.156) **differs** |
| cameras/IMG_3049.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.013 | 0.036 | 1.000 | 0.145, duplicate (duplicate, 0.152) | 0.191, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 1.192 | 1.189 | 1.348 | 1.179, similar (duplicate, 0.143) **differs** | 1.183, similar (duplicate, 0.154) **differs** |
| cameras/IMG_3137.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifimage_10bit.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 0.382 | 12.914 | 0.735 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.289 | 0.470 | 0.992 |  |  |
| samples/mpeg-C005.heic | 128x72 |  | 0.285 | 1.151 | 0.994 |  |  |
| samples/mpeg-C006.heic | 1280x720 |  | 0.289 | 44.584 | 0.992 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.249 | 0.459 | 0.734 |  |  |
| samples/mpeg-C008.heic | 1280x720 |  | 70.460 | 0.470 | 1.023 |  |  |
| samples/mpeg-C013.heic | 1280x720 |  | 79.719 | 79.695 | 1.005 |  |  |
| samples/mpeg-C014.heic | 1280x720 |  | 80.067 | 0.470 | 0.955 |  |  |
| samples/mpeg-C016.heic | 1280x720 |  | 0.289 | 0.470 | 0.992 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.268 | 0.444 | 0.734 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.233 | 0.499 | 0.991 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.289 | 0.470 | 0.992 |  |  |
| samples/samsung_hdr.heic | 3000x4000 |  | 0.018 | 0.043 | 1.000 |  |  |

## android-30-conv

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 1.337 | 1.340 | 1.199 | 0.291, duplicate (duplicate, 0.139) | 1.349, similar (duplicate, 0.162) **differs** |
| cameras/IMG_3043.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 1.335 | 1.336 | 1.200 | 0.294, duplicate (duplicate, 0.125) | 1.348, similar (duplicate, 0.148) **differs** |
| cameras/IMG_3043.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 1.343 | 1.342 | 1.261 | 0.448, duplicate (duplicate, 0.107) | 1.370, similar (duplicate, 0.116) **differs** |
| cameras/IMG_3044.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 1.337 | 1.335 | 1.263 | 0.440, duplicate (duplicate, 0.108) | 1.364, similar (duplicate, 0.124) **differs** |
| cameras/IMG_3044.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 1.016 | 1.024 | 1.220 | 0.667, similar (duplicate, 0.135) **differs** | 1.077, similar (duplicate, 0.165) **differs** |
| cameras/IMG_3049.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 1.012 | 1.020 | 1.227 | 0.665, similar (duplicate, 0.129) **differs** | 1.077, similar (duplicate, 0.156) **differs** |
| cameras/IMG_3049.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 1.189 | 1.190 | 1.350 | 0.215, duplicate (duplicate, 0.152) | 1.179, similar (duplicate, 0.160) **differs** |
| cameras/IMG_3137.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 1.192 | 1.189 | 1.348 | 0.216, duplicate (duplicate, 0.143) | 1.183, similar (duplicate, 0.154) **differs** |
| cameras/IMG_3137.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifimage_10bit.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 0.124 | 13.676 | 0.996 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.289 | 0.470 | 0.992 |  |  |
| samples/mpeg-C005.heic | 128x72 |  | 0.285 | 1.151 | 0.994 |  |  |
| samples/mpeg-C006.heic | 1280x720 |  | 0.289 | 44.584 | 0.992 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.229 | 0.473 | 0.993 |  |  |
| samples/mpeg-C008.heic | 1280x720 |  | 70.460 | 0.470 | 1.023 |  |  |
| samples/mpeg-C013.heic | 1280x720 |  | 79.719 | 79.695 | 1.005 |  |  |
| samples/mpeg-C014.heic | 1280x720 |  | 80.067 | 0.470 | 0.955 |  |  |
| samples/mpeg-C016.heic | 1280x720 |  | 0.289 | 0.470 | 0.992 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.246 | 0.457 | 0.992 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.233 | 0.499 | 0.991 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.289 | 0.470 | 0.992 |  |  |
| samples/samsung_hdr.heic | 3000x4000 |  | 0.126 | 0.137 | 1.001 |  |  |

## android-30-mc

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.031 | 0.052 | 1.000 | 0.139, duplicate (duplicate, 0.139) | 0.146, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8-big.heic | 5712x4284 |  | 0.032 | 0.049 | 1.000 | 0.136, duplicate (duplicate, 0.137) | 0.144, duplicate (duplicate, 0.160) |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.029 | 0.051 | 1.000 | 0.132, duplicate (duplicate, 0.125) | 0.133, duplicate (duplicate, 0.148) |
| cameras/IMG_3043.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w420s8.heic | 5712x4284 |  | 0.031 | 0.047 | 1.001 | 0.137, duplicate (duplicate, 0.138) | 0.145, duplicate (duplicate, 0.161) |
| cameras/IMG_3043.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.018 | 0.050 | 1.000 | 0.100, duplicate (duplicate, 0.107) | 0.120, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8-big.heic | 4284x5712 |  | 0.019 | 0.047 | 1.000 | 0.098, duplicate (duplicate, 0.107) | 0.119, duplicate (duplicate, 0.115) |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 0.021 | 0.048 | 1.000 | 0.107, duplicate (duplicate, 0.108) | 0.119, duplicate (duplicate, 0.124) |
| cameras/IMG_3044.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w420s8.heic | 4284x5712 |  | 0.021 | 0.050 | 1.000 | 0.101, duplicate (duplicate, 0.110) | 0.119, duplicate (duplicate, 0.115) |
| cameras/IMG_3044.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.021 | 0.046 | 1.000 | 0.147, duplicate (duplicate, 0.135) | 0.165, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 0.028 | 0.041 | 1.000 | 0.139, duplicate (duplicate, 0.129) | 0.149, duplicate (duplicate, 0.156) |
| cameras/IMG_3049.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.013 | 0.036 | 1.000 | 0.145, duplicate (duplicate, 0.152) | 0.155, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.010 | 0.031 | 1.000 | 0.140, duplicate (duplicate, 0.143) | 0.151, duplicate (duplicate, 0.154) |
| cameras/IMG_3137.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifimage_10bit.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 0.382 | 12.914 | 0.735 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.258 | 0.463 | 0.734 |  |  |
| samples/mpeg-C005.heic | 128x72 |  | 0.404 | 1.106 | 0.741 |  |  |
| samples/mpeg-C006.heic | 1280x720 |  | 0.258 | 41.084 | 0.734 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.249 | 0.459 | 0.734 |  |  |
| samples/mpeg-C008.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C013.heic | 1280x720 |  | 74.483 | 74.468 | 0.744 |  |  |
| samples/mpeg-C014.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C016.heic | 1280x720 |  | 0.258 | 0.463 | 0.734 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.268 | 0.444 | 0.734 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.262 | 0.478 | 0.732 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.258 | 0.463 | 0.734 |  |  |
| samples/samsung_hdr.heic | 3000x4000 |  | 0.018 | 0.043 | 1.000 |  |  |

## android-34-adr

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.031 | 0.052 | 1.000 | 0.139, duplicate (duplicate, 0.139) | 0.146, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.052 | 0.088 | 1.000 | 0.166, duplicate (duplicate, 0.125) | 0.171, duplicate (duplicate, 0.148) |
| cameras/IMG_3043.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.018 | 0.050 | 1.000 | 0.100, duplicate (duplicate, 0.107) | 0.120, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 0.086 | 0.091 | 1.000 | 0.137, duplicate (duplicate, 0.108) | 0.155, duplicate (duplicate, 0.124) |
| cameras/IMG_3044.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.021 | 0.046 | 1.000 | 0.147, duplicate (duplicate, 0.135) | 0.165, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 0.126 | 0.141 | 1.000 | 0.201, duplicate (duplicate, 0.129) | 0.212, duplicate (duplicate, 0.156) |
| cameras/IMG_3049.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.013 | 0.036 | 1.000 | 0.145, duplicate (duplicate, 0.152) | 0.155, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.024 | 0.043 | 1.000 | 0.146, duplicate (duplicate, 0.143) | 0.155, duplicate (duplicate, 0.154) |
| cameras/IMG_3137.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifimage_10bit.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 0.382 | 12.914 | 0.735 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/mpeg-C005.heic | 128x72 |  | 0.285 | 1.153 | 0.994 |  |  |
| samples/mpeg-C006.heic | 1280x720 |  | 0.289 | 44.581 | 0.992 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.249 | 0.459 | 0.734 |  |  |
| samples/mpeg-C008.heic | 1280x720 |  | 70.456 | 0.472 | 1.024 |  |  |
| samples/mpeg-C013.heic | 1280x720 |  | 79.715 | 79.691 | 1.005 |  |  |
| samples/mpeg-C014.heic | 1280x720 |  | 80.063 | 0.472 | 0.955 |  |  |
| samples/mpeg-C016.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.268 | 0.444 | 0.734 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.234 | 0.501 | 0.991 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/samsung_hdr.heic | 3000x4000 |  | 0.018 | 0.043 | 1.000 |  |  |

## android-34-conv

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.047 | 0.084 | 1.000 | 0.151, duplicate (duplicate, 0.139) | 0.187, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.052 | 0.088 | 1.000 | 0.140, duplicate (duplicate, 0.125) | 0.171, duplicate (duplicate, 0.148) |
| cameras/IMG_3043.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.098 | 0.105 | 1.000 | 0.107, duplicate (duplicate, 0.107) | 0.158, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 0.086 | 0.091 | 1.000 | 0.116, duplicate (duplicate, 0.108) | 0.155, duplicate (duplicate, 0.124) |
| cameras/IMG_3044.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.126 | 0.140 | 1.000 | 0.166, duplicate (duplicate, 0.135) | 0.223, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 0.126 | 0.141 | 1.000 | 0.167, duplicate (duplicate, 0.129) | 0.212, duplicate (duplicate, 0.156) |
| cameras/IMG_3049.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.024 | 0.048 | 1.000 | 0.151, duplicate (duplicate, 0.152) | 0.159, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.024 | 0.043 | 1.000 | 0.143, duplicate (duplicate, 0.143) | 0.155, duplicate (duplicate, 0.154) |
| cameras/IMG_3137.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifimage_10bit.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 0.128 | 13.665 | 0.994 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/mpeg-C005.heic | 128x72 |  | 0.285 | 1.153 | 0.994 |  |  |
| samples/mpeg-C006.heic | 1280x720 |  | 0.289 | 44.581 | 0.992 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.229 | 0.474 | 0.993 |  |  |
| samples/mpeg-C008.heic | 1280x720 |  | 70.456 | 0.472 | 1.024 |  |  |
| samples/mpeg-C013.heic | 1280x720 |  | 79.715 | 79.691 | 1.005 |  |  |
| samples/mpeg-C014.heic | 1280x720 |  | 80.063 | 0.472 | 0.955 |  |  |
| samples/mpeg-C016.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.246 | 0.459 | 0.992 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.234 | 0.501 | 0.991 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/samsung_hdr.heic | 3000x4000 |  | 0.042 | 0.063 | 1.000 |  |  |

## android-34-mc

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.031 | 0.052 | 1.000 | 0.139, duplicate (duplicate, 0.139) | 0.146, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.029 | 0.051 | 1.000 | 0.132, duplicate (duplicate, 0.125) | 0.133, duplicate (duplicate, 0.148) |
| cameras/IMG_3043.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.018 | 0.050 | 1.000 | 0.100, duplicate (duplicate, 0.107) | 0.120, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 0.021 | 0.048 | 1.000 | 0.107, duplicate (duplicate, 0.108) | 0.119, duplicate (duplicate, 0.124) |
| cameras/IMG_3044.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.021 | 0.046 | 1.000 | 0.147, duplicate (duplicate, 0.135) | 0.165, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 0.028 | 0.041 | 1.000 | 0.139, duplicate (duplicate, 0.129) | 0.149, duplicate (duplicate, 0.156) |
| cameras/IMG_3049.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.013 | 0.036 | 1.000 | 0.145, duplicate (duplicate, 0.152) | 0.155, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.010 | 0.031 | 1.000 | 0.140, duplicate (duplicate, 0.143) | 0.151, duplicate (duplicate, 0.154) |
| cameras/IMG_3137.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifimage_10bit.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 0.382 | 12.914 | 0.735 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.258 | 0.463 | 0.734 |  |  |
| samples/mpeg-C005.heic | 128x72 |  | 0.404 | 1.106 | 0.741 |  |  |
| samples/mpeg-C006.heic | 1280x720 |  | 0.258 | 41.084 | 0.734 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.249 | 0.459 | 0.734 |  |  |
| samples/mpeg-C008.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C013.heic | 1280x720 |  | 74.483 | 74.468 | 0.744 |  |  |
| samples/mpeg-C014.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C016.heic | 1280x720 |  | 0.258 | 0.463 | 0.734 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.268 | 0.444 | 0.734 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.262 | 0.478 | 0.732 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.258 | 0.463 | 0.734 |  |  |
| samples/samsung_hdr.heic | 3000x4000 |  | 0.018 | 0.043 | 1.000 |  |  |

## android-36-adr

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.031 | 0.052 | 1.000 | 0.139, duplicate (duplicate, 0.139) | 0.146, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.052 | 0.088 | 1.000 | 0.166, duplicate (duplicate, 0.125) | 0.171, duplicate (duplicate, 0.148) |
| cameras/IMG_3043.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.018 | 0.050 | 1.000 | 0.100, duplicate (duplicate, 0.107) | 0.120, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 0.086 | 0.091 | 1.000 | 0.137, duplicate (duplicate, 0.108) | 0.155, duplicate (duplicate, 0.124) |
| cameras/IMG_3044.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.021 | 0.046 | 1.000 | 0.147, duplicate (duplicate, 0.135) | 0.165, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 0.126 | 0.141 | 1.000 | 0.201, duplicate (duplicate, 0.129) | 0.212, duplicate (duplicate, 0.156) |
| cameras/IMG_3049.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.013 | 0.036 | 1.000 | 0.145, duplicate (duplicate, 0.152) | 0.155, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.024 | 0.043 | 1.000 | 0.146, duplicate (duplicate, 0.143) | 0.155, duplicate (duplicate, 0.154) |
| cameras/IMG_3137.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifimage_10bit.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 0.382 | 12.914 | 0.735 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/mpeg-C005.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C006.heic | 1280x720 |  | 0.289 | 44.581 | 0.992 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.249 | 0.459 | 0.734 |  |  |
| samples/mpeg-C008.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C013.heic | 300x300 |  | 0.306 | 0.502 | 0.993 |  |  |
| samples/mpeg-C014.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C016.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.268 | 0.444 | 0.734 |  |  |
| samples/mpeg-C023.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C024.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/samsung_hdr.heic | 3000x4000 |  | 0.018 | 0.043 | 1.000 |  |  |

## android-36-conv

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.047 | 0.084 | 1.000 | 0.151, duplicate (duplicate, 0.139) | 0.187, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.052 | 0.088 | 1.000 | 0.140, duplicate (duplicate, 0.125) | 0.171, duplicate (duplicate, 0.148) |
| cameras/IMG_3043.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.098 | 0.105 | 1.000 | 0.107, duplicate (duplicate, 0.107) | 0.158, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 0.086 | 0.091 | 1.000 | 0.116, duplicate (duplicate, 0.108) | 0.155, duplicate (duplicate, 0.124) |
| cameras/IMG_3044.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.126 | 0.140 | 1.000 | 0.166, duplicate (duplicate, 0.135) | 0.223, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 0.126 | 0.141 | 1.000 | 0.167, duplicate (duplicate, 0.129) | 0.212, duplicate (duplicate, 0.156) |
| cameras/IMG_3049.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.024 | 0.048 | 1.000 | 0.151, duplicate (duplicate, 0.152) | 0.159, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.024 | 0.043 | 1.000 | 0.143, duplicate (duplicate, 0.143) | 0.155, duplicate (duplicate, 0.154) |
| cameras/IMG_3137.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifimage_10bit.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 0.128 | 13.665 | 0.994 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/mpeg-C005.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C006.heic | 1280x720 |  | 0.289 | 44.581 | 0.992 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.229 | 0.474 | 0.993 |  |  |
| samples/mpeg-C008.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C013.heic | 300x300 |  | 0.306 | 0.502 | 0.993 |  |  |
| samples/mpeg-C014.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C016.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.246 | 0.459 | 0.992 |  |  |
| samples/mpeg-C023.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C024.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/samsung_hdr.heic | 3000x4000 |  | 0.042 | 0.063 | 1.000 |  |  |

## android-36-mc

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.031 | 0.052 | 1.000 | 0.139, duplicate (duplicate, 0.139) | 0.146, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.029 | 0.051 | 1.000 | 0.132, duplicate (duplicate, 0.125) | 0.133, duplicate (duplicate, 0.148) |
| cameras/IMG_3043.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.018 | 0.050 | 1.000 | 0.100, duplicate (duplicate, 0.107) | 0.120, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 0.021 | 0.048 | 1.000 | 0.107, duplicate (duplicate, 0.108) | 0.119, duplicate (duplicate, 0.124) |
| cameras/IMG_3044.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.021 | 0.046 | 1.000 | 0.147, duplicate (duplicate, 0.135) | 0.165, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 0.028 | 0.041 | 1.000 | 0.139, duplicate (duplicate, 0.129) | 0.149, duplicate (duplicate, 0.156) |
| cameras/IMG_3049.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.013 | 0.036 | 1.000 | 0.145, duplicate (duplicate, 0.152) | 0.155, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.010 | 0.031 | 1.000 | 0.140, duplicate (duplicate, 0.143) | 0.151, duplicate (duplicate, 0.154) |
| cameras/IMG_3137.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifimage_10bit.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 0.382 | 12.914 | 0.735 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.258 | 0.463 | 0.734 |  |  |
| samples/mpeg-C005.heic | 128x72 |  | 0.404 | 1.106 | 0.741 |  |  |
| samples/mpeg-C006.heic | 1280x720 |  | 0.258 | 41.084 | 0.734 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.249 | 0.459 | 0.734 |  |  |
| samples/mpeg-C008.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C013.heic | 1280x720 |  | 74.483 | 74.468 | 0.744 |  |  |
| samples/mpeg-C014.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C016.heic | 1280x720 |  | 0.258 | 0.463 | 0.734 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.268 | 0.444 | 0.734 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.262 | 0.478 | 0.732 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.258 | 0.463 | 0.734 |  |  |
| samples/samsung_hdr.heic | 3000x4000 |  | 0.018 | 0.043 | 1.000 |  |  |

## android-37.0-adr

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.031 | 0.052 | 1.000 | 0.139, duplicate (duplicate, 0.139) | 0.146, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.052 | 0.088 | 1.000 | 0.166, duplicate (duplicate, 0.125) | 0.171, duplicate (duplicate, 0.148) |
| cameras/IMG_3043.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.018 | 0.050 | 1.000 | 0.100, duplicate (duplicate, 0.107) | 0.120, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 0.086 | 0.091 | 1.000 | 0.137, duplicate (duplicate, 0.108) | 0.155, duplicate (duplicate, 0.124) |
| cameras/IMG_3044.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.021 | 0.046 | 1.000 | 0.147, duplicate (duplicate, 0.135) | 0.165, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 0.126 | 0.141 | 1.000 | 0.201, duplicate (duplicate, 0.129) | 0.212, duplicate (duplicate, 0.156) |
| cameras/IMG_3049.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.013 | 0.036 | 1.000 | 0.145, duplicate (duplicate, 0.152) | 0.155, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.024 | 0.043 | 1.000 | 0.146, duplicate (duplicate, 0.143) | 0.155, duplicate (duplicate, 0.154) |
| cameras/IMG_3137.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifimage_10bit.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 0.382 | 12.914 | 0.735 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/mpeg-C005.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C006.heic | 1280x720 |  | 3.790 | 46.761 | 0.985 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.249 | 0.459 | 0.734 |  |  |
| samples/mpeg-C008.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C013.heic | 300x300 |  | 0.306 | 0.502 | 0.993 |  |  |
| samples/mpeg-C014.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C016.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.268 | 0.444 | 0.734 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.234 | 0.501 | 0.991 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/samsung_hdr.heic | 3000x4000 |  | 0.018 | 0.043 | 1.000 |  |  |

## android-37.0-conv

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.047 | 0.084 | 1.000 | 0.151, duplicate (duplicate, 0.139) | 0.187, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.052 | 0.088 | 1.000 | 0.140, duplicate (duplicate, 0.125) | 0.171, duplicate (duplicate, 0.148) |
| cameras/IMG_3043.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 0.086 | 0.091 | 1.000 | 0.116, duplicate (duplicate, 0.108) | 0.155, duplicate (duplicate, 0.124) |
| cameras/IMG_3044.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.126 | 0.140 | 1.000 | 0.166, duplicate (duplicate, 0.135) | 0.223, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 0.126 | 0.141 | 1.000 | 0.167, duplicate (duplicate, 0.129) | 0.212, duplicate (duplicate, 0.156) |
| cameras/IMG_3049.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.024 | 0.048 | 1.000 | 0.151, duplicate (duplicate, 0.152) | 0.159, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.024 | 0.043 | 1.000 | 0.143, duplicate (duplicate, 0.143) | 0.155, duplicate (duplicate, 0.154) |
| cameras/IMG_3137.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifimage_10bit.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 0.128 | 13.665 | 0.994 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/mpeg-C005.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C006.heic | 1280x720 |  | 3.790 | 46.761 | 0.985 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.229 | 0.474 | 0.993 |  |  |
| samples/mpeg-C008.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C013.heic | 300x300 |  | 0.306 | 0.502 | 0.993 |  |  |
| samples/mpeg-C014.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C016.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.246 | 0.459 | 0.992 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.234 | 0.501 | 0.991 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.289 | 0.472 | 0.992 |  |  |
| samples/samsung_hdr.heic | 3000x4000 |  | 0.042 | 0.063 | 1.000 |  |  |

## android-37.0-mc

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.031 | 0.052 | 1.000 | 0.139, duplicate (duplicate, 0.139) | 0.146, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.029 | 0.051 | 1.000 | 0.132, duplicate (duplicate, 0.125) | 0.133, duplicate (duplicate, 0.148) |
| cameras/IMG_3043.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3043.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.018 | 0.050 | 1.000 | 0.100, duplicate (duplicate, 0.107) | 0.120, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8-big.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 0.021 | 0.048 | 1.000 | 0.107, duplicate (duplicate, 0.108) | 0.119, duplicate (duplicate, 0.124) |
| cameras/IMG_3044.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w420s8.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3044.w422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.021 | 0.046 | 1.000 | 0.147, duplicate (duplicate, 0.135) | 0.165, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 0.028 | 0.041 | 1.000 | 0.139, duplicate (duplicate, 0.129) | 0.149, duplicate (duplicate, 0.156) |
| cameras/IMG_3049.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3049.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.013 | 0.036 | 1.000 | 0.145, duplicate (duplicate, 0.152) | 0.155, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422pq-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s-t.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.g444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.010 | 0.031 | 1.000 | 0.140, duplicate (duplicate, 0.143) | 0.151, duplicate (duplicate, 0.154) |
| cameras/IMG_3137.i422s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| cameras/IMG_3137.i444s.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifimage_10bit.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 0.382 | 12.914 | 0.735 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.258 | 0.463 | 0.734 |  |  |
| samples/mpeg-C005.heic | 128x72 |  | 0.404 | 1.106 | 0.741 |  |  |
| samples/mpeg-C006.heic | 1280x720 |  | 0.258 | 41.084 | 0.734 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.249 | 0.459 | 0.734 |  |  |
| samples/mpeg-C008.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C013.heic | 1280x720 |  | 74.483 | 74.468 | 0.744 |  |  |
| samples/mpeg-C014.heic | **no**: ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'startIndex') | | | | | | |
| samples/mpeg-C016.heic | 1280x720 |  | 0.258 | 0.463 | 0.734 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.268 | 0.444 | 0.734 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.262 | 0.478 | 0.732 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.258 | 0.463 | 0.734 |  |  |
| samples/samsung_hdr.heic | 3000x4000 |  | 0.018 | 0.043 | 1.000 |  |  |

## imageio

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | 5712x4284 |  | 1.933 | 0.000 | 1.365 | 1.808, similar (similar, 1.612) | 1.800, similar (similar, 1.625) |
| cameras/IMG_3043.g420s.heic | 5712x4284 |  | 0.140 | 0.000 | 1.003 | 0.131, duplicate (duplicate, 0.207) | 0.291, duplicate (duplicate, 0.217) |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.059 | 0.000 | 1.001 | 0.126, duplicate (duplicate, 0.139) | 0.292, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | 5712x4284 |  | 1.928 | 0.000 | 1.365 | 1.800, similar (similar, 1.615) | 1.791, similar (similar, 1.629) |
| cameras/IMG_3043.g422pq-t.heic | 5712x4284 |  | 5.319 | 0.000 | 2.797 | 0.976, similar (not matched, 7.012) **differs** | 0.970, similar (not matched, 6.997) **differs** |
| cameras/IMG_3043.g422s-t.heic | 5712x4284 |  | 0.137 | 0.000 | 1.003 | 0.130, duplicate (duplicate, 0.206) | 0.291, duplicate (duplicate, 0.216) |
| cameras/IMG_3043.g422s.heic | 5712x4284 |  | 0.137 | 0.000 | 1.003 | 0.130, duplicate (duplicate, 0.206) | 0.291, duplicate (duplicate, 0.216) |
| cameras/IMG_3043.g444s.heic | 5712x4284 |  | 0.143 | 0.000 | 1.004 | 0.127, duplicate (duplicate, 0.206) | 0.294, duplicate (duplicate, 0.217) |
| cameras/IMG_3043.i420s.heic | 3072x2304 |  | 0.133 | 0.000 | 1.004 | 0.126, duplicate (duplicate, 0.196) | 0.291, duplicate (duplicate, 0.207) |
| cameras/IMG_3043.i420s8-big.heic | 5712x4284 |  | 0.056 | 0.000 | 1.001 | 0.126, duplicate (duplicate, 0.137) | 0.291, duplicate (duplicate, 0.160) |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.062 | 0.000 | 1.002 | 0.119, duplicate (duplicate, 0.125) | 0.295, duplicate (duplicate, 0.148) |
| cameras/IMG_3043.i422s.heic | 3072x2304 |  | 0.138 | 0.000 | 1.003 | 0.128, duplicate (duplicate, 0.200) | 0.290, duplicate (duplicate, 0.211) |
| cameras/IMG_3043.i444s.heic | 3072x2304 |  | 0.140 | 0.000 | 1.003 | 0.129, duplicate (duplicate, 0.201) | 0.294, duplicate (duplicate, 0.210) |
| cameras/IMG_3043.w420s8.heic | 5712x4284 |  | 0.056 | 0.000 | 1.002 | 0.126, duplicate (duplicate, 0.138) | 0.290, duplicate (duplicate, 0.161) |
| cameras/IMG_3043.w422s-t.heic | 5712x4284 |  | 0.139 | 0.000 | 1.004 | 0.125, duplicate (duplicate, 0.205) | 0.291, duplicate (duplicate, 0.216) |
| cameras/IMG_3044.g420hlg-t.heic | 4284x5712 |  | 3.108 | 0.000 | 0.896 | 1.600, similar (similar, 3.026) | 1.586, similar (similar, 3.035) |
| cameras/IMG_3044.g420s.heic | 4284x5712 |  | 0.135 | 0.000 | 1.002 | 0.114, duplicate (duplicate, 0.156) | 0.288, duplicate (duplicate, 0.166) |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.053 | 0.000 | 1.000 | 0.107, duplicate (duplicate, 0.107) | 0.274, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | 4284x5712 |  | 3.103 | 0.000 | 0.896 | 1.599, similar (similar, 3.022) | 1.588, similar (similar, 3.031) |
| cameras/IMG_3044.g422pq-t.heic | 4284x5712 |  | 5.098 | 0.000 | 1.693 | 0.884, similar (not matched, 6.485) **differs** | 0.893, similar (not matched, 6.482) **differs** |
| cameras/IMG_3044.g422s-t.heic | 4284x5712 |  | 0.134 | 0.000 | 1.002 | 0.108, duplicate (duplicate, 0.158) | 0.286, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.g422s.heic | 4284x5712 |  | 0.134 | 0.000 | 1.002 | 0.108, duplicate (duplicate, 0.158) | 0.286, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.g444s.heic | 4284x5712 |  | 0.139 | 0.000 | 1.003 | 0.112, duplicate (duplicate, 0.159) | 0.289, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.i420s.heic | 2304x3072 |  | 0.137 | 0.000 | 1.002 | 0.121, duplicate (duplicate, 0.156) | 0.290, duplicate (duplicate, 0.161) |
| cameras/IMG_3044.i420s8-big.heic | 4284x5712 |  | 0.050 | 0.000 | 1.000 | 0.108, duplicate (duplicate, 0.107) | 0.274, duplicate (duplicate, 0.115) |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 0.046 | 0.000 | 1.000 | 0.110, duplicate (duplicate, 0.108) | 0.279, duplicate (duplicate, 0.124) |
| cameras/IMG_3044.i422s.heic | 2304x3072 |  | 0.137 | 0.000 | 1.003 | 0.129, duplicate (duplicate, 0.162) | 0.279, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.i444s.heic | 2304x3072 |  | 0.137 | 0.000 | 1.003 | 0.116, duplicate (duplicate, 0.150) | 0.286, duplicate (duplicate, 0.159) |
| cameras/IMG_3044.w420s8.heic | 4284x5712 |  | 0.054 | 0.000 | 1.000 | 0.108, duplicate (duplicate, 0.110) | 0.273, duplicate (duplicate, 0.115) |
| cameras/IMG_3044.w422s-t.heic | 4284x5712 |  | 0.133 | 0.000 | 1.002 | 0.108, duplicate (duplicate, 0.158) | 0.286, duplicate (duplicate, 0.168) |
| cameras/IMG_3049.g420hlg-t.heic | 4284x5712 |  | 2.034 | 0.000 | 0.897 | 0.884, similar (similar, 2.554) | 0.893, similar (similar, 2.542) |
| cameras/IMG_3049.g420s.heic | 4284x5712 |  | 0.167 | 0.000 | 1.003 | 0.150, duplicate (duplicate, 0.208) | 0.281, duplicate (duplicate, 0.234) |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.046 | 0.000 | 1.001 | 0.156, duplicate (duplicate, 0.135) | 0.292, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | 4284x5712 |  | 2.036 | 0.000 | 0.897 | 0.884, similar (similar, 2.554) | 0.892, similar (similar, 2.542) |
| cameras/IMG_3049.g422pq-t.heic | 4284x5712 |  | 2.862 | 0.000 | 2.198 | 1.254, similar (not matched, 3.728) **differs** | 1.249, similar (not matched, 3.723) **differs** |
| cameras/IMG_3049.g422s-t.heic | 4284x5712 |  | 0.164 | 0.000 | 1.002 | 0.151, duplicate (duplicate, 0.207) | 0.280, duplicate (duplicate, 0.233) |
| cameras/IMG_3049.g422s.heic | 4284x5712 |  | 0.164 | 0.000 | 1.002 | 0.151, duplicate (duplicate, 0.207) | 0.280, duplicate (duplicate, 0.233) |
| cameras/IMG_3049.g444s.heic | 4284x5712 |  | 0.165 | 0.000 | 1.003 | 0.153, duplicate (duplicate, 0.212) | 0.279, duplicate (duplicate, 0.239) |
| cameras/IMG_3049.i420s.heic | 2304x3072 |  | 0.169 | 0.000 | 1.001 | 0.149, duplicate (duplicate, 0.208) | 0.281, duplicate (duplicate, 0.230) |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 0.043 | 0.000 | 0.999 | 0.143, duplicate (duplicate, 0.129) | 0.294, duplicate (duplicate, 0.156) |
| cameras/IMG_3049.i422s.heic | 2304x3072 |  | 0.174 | 0.000 | 1.001 | 0.167, duplicate (duplicate, 0.219) | 0.276, duplicate (duplicate, 0.239) |
| cameras/IMG_3049.i444s.heic | 2304x3072 |  | 0.177 | 0.000 | 1.002 | 0.152, duplicate (duplicate, 0.213) | 0.280, duplicate (duplicate, 0.239) |
| cameras/IMG_3137.g420hlg-t.heic | 4284x5712 |  | 2.480 | 0.000 | 0.808 | 1.509, similar (similar, 1.962) | 1.504, similar (similar, 1.967) |
| cameras/IMG_3137.g420s.heic | 4284x5712 |  | 0.111 | 0.000 | 1.002 | 0.102, duplicate (duplicate, 0.142) | 0.271, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.041 | 0.000 | 1.001 | 0.162, duplicate (duplicate, 0.152) | 0.290, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | 4284x5712 |  | 2.479 | 0.000 | 0.809 | 1.508, similar (similar, 1.962) | 1.503, similar (similar, 1.966) |
| cameras/IMG_3137.g422pq-t.heic | 4284x5712 |  | 4.893 | 0.000 | 2.192 | 0.855, similar (not matched, 6.625) **differs** | 0.872, similar (not matched, 6.624) **differs** |
| cameras/IMG_3137.g422s-t.heic | 4284x5712 |  | 0.113 | 0.000 | 1.001 | 0.099, duplicate (duplicate, 0.142) | 0.273, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g422s.heic | 4284x5712 |  | 0.113 | 0.000 | 1.001 | 0.099, duplicate (duplicate, 0.142) | 0.273, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g444s.heic | 4284x5712 |  | 0.111 | 0.000 | 1.001 | 0.098, duplicate (duplicate, 0.142) | 0.273, duplicate (duplicate, 0.138) |
| cameras/IMG_3137.i420s.heic | 2304x3072 |  | 0.114 | 0.000 | 1.001 | 0.103, duplicate (duplicate, 0.143) | 0.276, duplicate (duplicate, 0.134) |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.037 | 0.000 | 1.000 | 0.154, duplicate (duplicate, 0.143) | 0.294, duplicate (duplicate, 0.154) |
| cameras/IMG_3137.i422s.heic | 2304x3072 |  | 0.118 | 0.000 | 1.001 | 0.107, duplicate (duplicate, 0.145) | 0.277, duplicate (duplicate, 0.136) |
| cameras/IMG_3137.i444s.heic | 2304x3072 |  | 0.114 | 0.000 | 1.001 | 0.107, duplicate (duplicate, 0.142) | 0.276, duplicate (duplicate, 0.133) |
| samples/cts-heifimage_10bit.heic | 4096x3072 |  | 0.147 | 0.000 | 1.000 |  |  |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 13.661 | 0.000 | 2.122 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.513 | 0.000 | 1.000 |  |  |
| samples/mpeg-C005.heic | 1280x720 |  | 1.155 | 0.000 | 0.328 |  |  |
| samples/mpeg-C006.heic | 1280x720 |  | 44.617 | 0.000 | 0.269 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.485 | 0.000 | 0.998 |  |  |
| samples/mpeg-C008.heic | 1280x720 |  | 70.691 | 0.000 | 1.032 |  |  |
| samples/mpeg-C013.heic | 300x300 |  | 0.507 | 0.000 | 1.003 |  |  |
| samples/mpeg-C014.heic | 1280x720 |  | 80.335 | 0.000 | 0.963 |  |  |
| samples/mpeg-C016.heic | 1280x720 |  | 0.513 | 0.000 | 1.000 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.453 | 0.000 | 0.999 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.498 | 0.000 | 1.000 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.513 | 0.000 | 1.000 |  |  |
| samples/samsung_hdr.heic | 3000x4000 |  | 0.046 | 0.000 | 1.000 |  |  |

## magick

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | 5712x4284 |  | 0.000 | 1.933 | 1.000 | 1.612, similar (similar, 1.612) | 1.625, similar (similar, 1.625) |
| cameras/IMG_3043.g420s.heic | 5712x4284 |  | 0.000 | 0.140 | 1.000 | 0.207, duplicate (duplicate, 0.207) | 0.217, duplicate (duplicate, 0.217) |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.000 | 0.059 | 1.000 | 0.139, duplicate (duplicate, 0.139) | 0.162, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | 5712x4284 |  | 0.000 | 1.928 | 1.000 | 1.615, similar (similar, 1.615) | 1.629, similar (similar, 1.629) |
| cameras/IMG_3043.g422pq-t.heic | 5712x4284 |  | 0.000 | 5.319 | 1.000 | 7.012, not matched (not matched, 7.012) | 6.997, not matched (not matched, 6.997) |
| cameras/IMG_3043.g422s-t.heic | 5712x4284 |  | 0.000 | 0.137 | 1.000 | 0.206, duplicate (duplicate, 0.206) | 0.216, duplicate (duplicate, 0.216) |
| cameras/IMG_3043.g422s.heic | 5712x4284 |  | 0.000 | 0.137 | 1.000 | 0.206, duplicate (duplicate, 0.206) | 0.216, duplicate (duplicate, 0.216) |
| cameras/IMG_3043.g444s.heic | 5712x4284 |  | 0.000 | 0.143 | 1.000 | 0.206, duplicate (duplicate, 0.206) | 0.217, duplicate (duplicate, 0.217) |
| cameras/IMG_3043.i420s.heic | 3072x2304 |  | 0.000 | 0.133 | 1.000 | 0.196, duplicate (duplicate, 0.196) | 0.207, duplicate (duplicate, 0.207) |
| cameras/IMG_3043.i420s8-big.heic | 5712x4284 |  | 0.000 | 0.056 | 1.000 | 0.137, duplicate (duplicate, 0.137) | 0.160, duplicate (duplicate, 0.160) |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.000 | 0.062 | 1.000 | 0.125, duplicate (duplicate, 0.125) | 0.148, duplicate (duplicate, 0.148) |
| cameras/IMG_3043.i422s.heic | 3072x2304 |  | 0.000 | 0.138 | 1.000 | 0.200, duplicate (duplicate, 0.200) | 0.211, duplicate (duplicate, 0.211) |
| cameras/IMG_3043.i444s.heic | 3072x2304 |  | 0.000 | 0.140 | 1.000 | 0.201, duplicate (duplicate, 0.201) | 0.210, duplicate (duplicate, 0.210) |
| cameras/IMG_3043.w420s8.heic | 5712x4284 |  | 0.000 | 0.056 | 1.000 | 0.138, duplicate (duplicate, 0.138) | 0.161, duplicate (duplicate, 0.161) |
| cameras/IMG_3043.w422s-t.heic | 5712x4284 |  | 0.000 | 0.139 | 1.000 | 0.205, duplicate (duplicate, 0.205) | 0.216, duplicate (duplicate, 0.216) |
| cameras/IMG_3044.g420hlg-t.heic | 4284x5712 |  | 0.000 | 3.108 | 1.000 | 3.026, similar (similar, 3.026) | 3.035, similar (similar, 3.035) |
| cameras/IMG_3044.g420s.heic | 4284x5712 |  | 0.000 | 0.135 | 1.000 | 0.156, duplicate (duplicate, 0.156) | 0.166, duplicate (duplicate, 0.166) |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.000 | 0.053 | 1.000 | 0.107, duplicate (duplicate, 0.107) | 0.116, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | 4284x5712 |  | 0.000 | 3.103 | 1.000 | 3.022, similar (similar, 3.022) | 3.031, similar (similar, 3.031) |
| cameras/IMG_3044.g422pq-t.heic | 4284x5712 |  | 0.000 | 5.098 | 1.000 | 6.485, not matched (not matched, 6.485) | 6.482, not matched (not matched, 6.482) |
| cameras/IMG_3044.g422s-t.heic | 4284x5712 |  | 0.000 | 0.134 | 1.000 | 0.158, duplicate (duplicate, 0.158) | 0.168, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.g422s.heic | 4284x5712 |  | 0.000 | 0.134 | 1.000 | 0.158, duplicate (duplicate, 0.158) | 0.168, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.g444s.heic | 4284x5712 |  | 0.000 | 0.139 | 1.000 | 0.159, duplicate (duplicate, 0.159) | 0.168, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.i420s.heic | 2304x3072 |  | 0.000 | 0.137 | 1.000 | 0.156, duplicate (duplicate, 0.156) | 0.161, duplicate (duplicate, 0.161) |
| cameras/IMG_3044.i420s8-big.heic | 4284x5712 |  | 0.000 | 0.050 | 1.000 | 0.107, duplicate (duplicate, 0.107) | 0.115, duplicate (duplicate, 0.115) |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 0.000 | 0.046 | 1.000 | 0.108, duplicate (duplicate, 0.108) | 0.124, duplicate (duplicate, 0.124) |
| cameras/IMG_3044.i422s.heic | 2304x3072 |  | 0.000 | 0.137 | 1.000 | 0.162, duplicate (duplicate, 0.162) | 0.168, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.i444s.heic | 2304x3072 |  | 0.000 | 0.137 | 1.000 | 0.150, duplicate (duplicate, 0.150) | 0.159, duplicate (duplicate, 0.159) |
| cameras/IMG_3044.w420s8.heic | 4284x5712 |  | 0.000 | 0.054 | 1.000 | 0.110, duplicate (duplicate, 0.110) | 0.115, duplicate (duplicate, 0.115) |
| cameras/IMG_3044.w422s-t.heic | 4284x5712 |  | 0.000 | 0.133 | 1.000 | 0.158, duplicate (duplicate, 0.158) | 0.168, duplicate (duplicate, 0.168) |
| cameras/IMG_3049.g420hlg-t.heic | 4284x5712 |  | 0.000 | 2.034 | 1.000 | 2.554, similar (similar, 2.554) | 2.542, similar (similar, 2.542) |
| cameras/IMG_3049.g420s.heic | 4284x5712 |  | 0.000 | 0.167 | 1.000 | 0.208, duplicate (duplicate, 0.208) | 0.234, duplicate (duplicate, 0.234) |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.000 | 0.046 | 1.000 | 0.135, duplicate (duplicate, 0.135) | 0.165, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | 4284x5712 |  | 0.000 | 2.036 | 1.000 | 2.554, similar (similar, 2.554) | 2.542, similar (similar, 2.542) |
| cameras/IMG_3049.g422pq-t.heic | 4284x5712 |  | 0.000 | 2.862 | 1.000 | 3.728, not matched (not matched, 3.728) | 3.723, not matched (not matched, 3.723) |
| cameras/IMG_3049.g422s-t.heic | 4284x5712 |  | 0.000 | 0.164 | 1.000 | 0.207, duplicate (duplicate, 0.207) | 0.233, duplicate (duplicate, 0.233) |
| cameras/IMG_3049.g422s.heic | 4284x5712 |  | 0.000 | 0.164 | 1.000 | 0.207, duplicate (duplicate, 0.207) | 0.233, duplicate (duplicate, 0.233) |
| cameras/IMG_3049.g444s.heic | 4284x5712 |  | 0.000 | 0.165 | 1.000 | 0.212, duplicate (duplicate, 0.212) | 0.239, duplicate (duplicate, 0.239) |
| cameras/IMG_3049.i420s.heic | 2304x3072 |  | 0.000 | 0.169 | 1.000 | 0.208, duplicate (duplicate, 0.208) | 0.230, duplicate (duplicate, 0.230) |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 0.000 | 0.043 | 1.000 | 0.129, duplicate (duplicate, 0.129) | 0.156, duplicate (duplicate, 0.156) |
| cameras/IMG_3049.i422s.heic | 2304x3072 |  | 0.000 | 0.174 | 1.000 | 0.219, duplicate (duplicate, 0.219) | 0.239, duplicate (duplicate, 0.239) |
| cameras/IMG_3049.i444s.heic | 2304x3072 |  | 0.000 | 0.177 | 1.000 | 0.213, duplicate (duplicate, 0.213) | 0.239, duplicate (duplicate, 0.239) |
| cameras/IMG_3137.g420hlg-t.heic | 4284x5712 |  | 0.000 | 2.480 | 1.000 | 1.962, similar (similar, 1.962) | 1.967, similar (similar, 1.967) |
| cameras/IMG_3137.g420s.heic | 4284x5712 |  | 0.000 | 0.111 | 1.000 | 0.142, duplicate (duplicate, 0.142) | 0.137, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.000 | 0.041 | 1.000 | 0.152, duplicate (duplicate, 0.152) | 0.160, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | 4284x5712 |  | 0.000 | 2.479 | 1.000 | 1.962, similar (similar, 1.962) | 1.966, similar (similar, 1.966) |
| cameras/IMG_3137.g422pq-t.heic | 4284x5712 |  | 0.000 | 4.893 | 1.000 | 6.625, not matched (not matched, 6.625) | 6.624, not matched (not matched, 6.624) |
| cameras/IMG_3137.g422s-t.heic | 4284x5712 |  | 0.000 | 0.113 | 1.000 | 0.142, duplicate (duplicate, 0.142) | 0.137, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g422s.heic | 4284x5712 |  | 0.000 | 0.113 | 1.000 | 0.142, duplicate (duplicate, 0.142) | 0.137, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g444s.heic | 4284x5712 |  | 0.000 | 0.111 | 1.000 | 0.142, duplicate (duplicate, 0.142) | 0.138, duplicate (duplicate, 0.138) |
| cameras/IMG_3137.i420s.heic | 2304x3072 |  | 0.000 | 0.114 | 1.000 | 0.143, duplicate (duplicate, 0.143) | 0.134, duplicate (duplicate, 0.134) |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.000 | 0.037 | 1.000 | 0.143, duplicate (duplicate, 0.143) | 0.154, duplicate (duplicate, 0.154) |
| cameras/IMG_3137.i422s.heic | 2304x3072 |  | 0.000 | 0.118 | 1.000 | 0.145, duplicate (duplicate, 0.145) | 0.136, duplicate (duplicate, 0.136) |
| cameras/IMG_3137.i444s.heic | 2304x3072 |  | 0.000 | 0.114 | 1.000 | 0.142, duplicate (duplicate, 0.142) | 0.133, duplicate (duplicate, 0.133) |
| samples/cts-heifimage_10bit.heic | 4096x3072 |  | 0.000 | 0.147 | 1.000 |  |  |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 0.000 | 13.661 | 1.000 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.000 | 0.513 | 1.000 |  |  |
| samples/mpeg-C005.heic | 128x72 |  | 0.000 | 1.155 | 1.000 |  |  |
| samples/mpeg-C006.heic | 1280x720 |  | 0.000 | 44.617 | 1.000 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.000 | 0.485 | 1.000 |  |  |
| samples/mpeg-C008.heic | 720x1280 |  | 0.000 | 70.691 | 1.000 |  |  |
| samples/mpeg-C013.heic | 300x300 |  | 0.000 | 0.507 | 1.000 |  |  |
| samples/mpeg-C014.heic | 300x300 |  | 0.000 | 80.335 | 1.000 |  |  |
| samples/mpeg-C016.heic | 1280x720 |  | 0.000 | 0.513 | 1.000 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.000 | 0.453 | 1.000 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.000 | 0.498 | 1.000 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.000 | 0.513 | 1.000 |  |  |
| samples/samsung_hdr.heic | 3000x4000 |  | 0.000 | 0.046 | 1.000 |  |  |

## magick-mac

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | 5712x4284 |  | 0.000 | 1.933 | 1.000 | 1.612, similar (similar, 1.612) | 1.625, similar (similar, 1.625) |
| cameras/IMG_3043.g420s.heic | 5712x4284 |  | 0.000 | 0.140 | 1.000 | 0.207, duplicate (duplicate, 0.207) | 0.217, duplicate (duplicate, 0.217) |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.000 | 0.059 | 1.000 | 0.139, duplicate (duplicate, 0.139) | 0.162, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | 5712x4284 |  | 0.000 | 1.928 | 1.000 | 1.615, similar (similar, 1.615) | 1.629, similar (similar, 1.629) |
| cameras/IMG_3043.g422pq-t.heic | 5712x4284 |  | 0.000 | 5.319 | 1.000 | 7.012, not matched (not matched, 7.012) | 6.997, not matched (not matched, 6.997) |
| cameras/IMG_3043.g422s-t.heic | 5712x4284 |  | 0.000 | 0.137 | 1.000 | 0.206, duplicate (duplicate, 0.206) | 0.216, duplicate (duplicate, 0.216) |
| cameras/IMG_3043.g422s.heic | 5712x4284 |  | 0.000 | 0.137 | 1.000 | 0.206, duplicate (duplicate, 0.206) | 0.216, duplicate (duplicate, 0.216) |
| cameras/IMG_3043.g444s.heic | 5712x4284 |  | 0.000 | 0.143 | 1.000 | 0.206, duplicate (duplicate, 0.206) | 0.217, duplicate (duplicate, 0.217) |
| cameras/IMG_3043.i420s.heic | 3072x2304 |  | 0.000 | 0.133 | 1.000 | 0.196, duplicate (duplicate, 0.196) | 0.207, duplicate (duplicate, 0.207) |
| cameras/IMG_3043.i420s8-big.heic | 5712x4284 |  | 0.000 | 0.056 | 1.000 | 0.137, duplicate (duplicate, 0.137) | 0.160, duplicate (duplicate, 0.160) |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.000 | 0.062 | 1.000 | 0.125, duplicate (duplicate, 0.125) | 0.148, duplicate (duplicate, 0.148) |
| cameras/IMG_3043.i422s.heic | 3072x2304 |  | 0.000 | 0.138 | 1.000 | 0.200, duplicate (duplicate, 0.200) | 0.211, duplicate (duplicate, 0.211) |
| cameras/IMG_3043.i444s.heic | 3072x2304 |  | 0.000 | 0.140 | 1.000 | 0.201, duplicate (duplicate, 0.201) | 0.210, duplicate (duplicate, 0.210) |
| cameras/IMG_3043.w420s8.heic | 5712x4284 |  | 0.000 | 0.056 | 1.000 | 0.138, duplicate (duplicate, 0.138) | 0.161, duplicate (duplicate, 0.161) |
| cameras/IMG_3043.w422s-t.heic | 5712x4284 |  | 0.000 | 0.139 | 1.000 | 0.205, duplicate (duplicate, 0.205) | 0.216, duplicate (duplicate, 0.216) |
| cameras/IMG_3044.g420hlg-t.heic | 4284x5712 |  | 0.000 | 3.108 | 1.000 | 3.026, similar (similar, 3.026) | 3.035, similar (similar, 3.035) |
| cameras/IMG_3044.g420s.heic | 4284x5712 |  | 0.000 | 0.135 | 1.000 | 0.156, duplicate (duplicate, 0.156) | 0.166, duplicate (duplicate, 0.166) |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.000 | 0.053 | 1.000 | 0.107, duplicate (duplicate, 0.107) | 0.116, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | 4284x5712 |  | 0.000 | 3.103 | 1.000 | 3.022, similar (similar, 3.022) | 3.031, similar (similar, 3.031) |
| cameras/IMG_3044.g422pq-t.heic | 4284x5712 |  | 0.000 | 5.098 | 1.000 | 6.485, not matched (not matched, 6.485) | 6.482, not matched (not matched, 6.482) |
| cameras/IMG_3044.g422s-t.heic | 4284x5712 |  | 0.000 | 0.134 | 1.000 | 0.158, duplicate (duplicate, 0.158) | 0.168, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.g422s.heic | 4284x5712 |  | 0.000 | 0.134 | 1.000 | 0.158, duplicate (duplicate, 0.158) | 0.168, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.g444s.heic | 4284x5712 |  | 0.000 | 0.139 | 1.000 | 0.159, duplicate (duplicate, 0.159) | 0.168, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.i420s.heic | 2304x3072 |  | 0.000 | 0.137 | 1.000 | 0.156, duplicate (duplicate, 0.156) | 0.161, duplicate (duplicate, 0.161) |
| cameras/IMG_3044.i420s8-big.heic | 4284x5712 |  | 0.000 | 0.050 | 1.000 | 0.107, duplicate (duplicate, 0.107) | 0.115, duplicate (duplicate, 0.115) |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 0.000 | 0.046 | 1.000 | 0.108, duplicate (duplicate, 0.108) | 0.124, duplicate (duplicate, 0.124) |
| cameras/IMG_3044.i422s.heic | 2304x3072 |  | 0.000 | 0.137 | 1.000 | 0.162, duplicate (duplicate, 0.162) | 0.168, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.i444s.heic | 2304x3072 |  | 0.000 | 0.137 | 1.000 | 0.150, duplicate (duplicate, 0.150) | 0.159, duplicate (duplicate, 0.159) |
| cameras/IMG_3044.w420s8.heic | 4284x5712 |  | 0.000 | 0.054 | 1.000 | 0.110, duplicate (duplicate, 0.110) | 0.115, duplicate (duplicate, 0.115) |
| cameras/IMG_3044.w422s-t.heic | 4284x5712 |  | 0.000 | 0.133 | 1.000 | 0.158, duplicate (duplicate, 0.158) | 0.168, duplicate (duplicate, 0.168) |
| cameras/IMG_3049.g420hlg-t.heic | 4284x5712 |  | 0.000 | 2.034 | 1.000 | 2.554, similar (similar, 2.554) | 2.542, similar (similar, 2.542) |
| cameras/IMG_3049.g420s.heic | 4284x5712 |  | 0.000 | 0.167 | 1.000 | 0.208, duplicate (duplicate, 0.208) | 0.234, duplicate (duplicate, 0.234) |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.000 | 0.046 | 1.000 | 0.135, duplicate (duplicate, 0.135) | 0.165, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | 4284x5712 |  | 0.000 | 2.036 | 1.000 | 2.554, similar (similar, 2.554) | 2.542, similar (similar, 2.542) |
| cameras/IMG_3049.g422pq-t.heic | 4284x5712 |  | 0.000 | 2.862 | 1.000 | 3.728, not matched (not matched, 3.728) | 3.723, not matched (not matched, 3.723) |
| cameras/IMG_3049.g422s-t.heic | 4284x5712 |  | 0.000 | 0.164 | 1.000 | 0.207, duplicate (duplicate, 0.207) | 0.233, duplicate (duplicate, 0.233) |
| cameras/IMG_3049.g422s.heic | 4284x5712 |  | 0.000 | 0.164 | 1.000 | 0.207, duplicate (duplicate, 0.207) | 0.233, duplicate (duplicate, 0.233) |
| cameras/IMG_3049.g444s.heic | 4284x5712 |  | 0.000 | 0.165 | 1.000 | 0.212, duplicate (duplicate, 0.212) | 0.239, duplicate (duplicate, 0.239) |
| cameras/IMG_3049.i420s.heic | 2304x3072 |  | 0.000 | 0.169 | 1.000 | 0.208, duplicate (duplicate, 0.208) | 0.230, duplicate (duplicate, 0.230) |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 0.000 | 0.043 | 1.000 | 0.129, duplicate (duplicate, 0.129) | 0.156, duplicate (duplicate, 0.156) |
| cameras/IMG_3049.i422s.heic | 2304x3072 |  | 0.000 | 0.174 | 1.000 | 0.219, duplicate (duplicate, 0.219) | 0.239, duplicate (duplicate, 0.239) |
| cameras/IMG_3049.i444s.heic | 2304x3072 |  | 0.000 | 0.177 | 1.000 | 0.213, duplicate (duplicate, 0.213) | 0.239, duplicate (duplicate, 0.239) |
| cameras/IMG_3137.g420hlg-t.heic | 4284x5712 |  | 0.000 | 2.480 | 1.000 | 1.962, similar (similar, 1.962) | 1.967, similar (similar, 1.967) |
| cameras/IMG_3137.g420s.heic | 4284x5712 |  | 0.000 | 0.111 | 1.000 | 0.142, duplicate (duplicate, 0.142) | 0.137, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.000 | 0.041 | 1.000 | 0.152, duplicate (duplicate, 0.152) | 0.160, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | 4284x5712 |  | 0.000 | 2.479 | 1.000 | 1.962, similar (similar, 1.962) | 1.966, similar (similar, 1.966) |
| cameras/IMG_3137.g422pq-t.heic | 4284x5712 |  | 0.000 | 4.893 | 1.000 | 6.625, not matched (not matched, 6.625) | 6.624, not matched (not matched, 6.624) |
| cameras/IMG_3137.g422s-t.heic | 4284x5712 |  | 0.000 | 0.113 | 1.000 | 0.142, duplicate (duplicate, 0.142) | 0.137, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g422s.heic | 4284x5712 |  | 0.000 | 0.113 | 1.000 | 0.142, duplicate (duplicate, 0.142) | 0.137, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g444s.heic | 4284x5712 |  | 0.000 | 0.111 | 1.000 | 0.142, duplicate (duplicate, 0.142) | 0.138, duplicate (duplicate, 0.138) |
| cameras/IMG_3137.i420s.heic | 2304x3072 |  | 0.000 | 0.114 | 1.000 | 0.143, duplicate (duplicate, 0.143) | 0.134, duplicate (duplicate, 0.134) |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.000 | 0.037 | 1.000 | 0.143, duplicate (duplicate, 0.143) | 0.154, duplicate (duplicate, 0.154) |
| cameras/IMG_3137.i422s.heic | 2304x3072 |  | 0.000 | 0.118 | 1.000 | 0.145, duplicate (duplicate, 0.145) | 0.136, duplicate (duplicate, 0.136) |
| cameras/IMG_3137.i444s.heic | 2304x3072 |  | 0.000 | 0.114 | 1.000 | 0.142, duplicate (duplicate, 0.142) | 0.133, duplicate (duplicate, 0.133) |
| samples/cts-heifimage_10bit.heic | 4096x3072 |  | 0.000 | 0.147 | 1.000 |  |  |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 0.000 | 13.661 | 1.000 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.000 | 0.513 | 1.000 |  |  |
| samples/mpeg-C005.heic | 128x72 |  | 0.000 | 1.155 | 1.000 |  |  |
| samples/mpeg-C006.heic | 1280x720 |  | 0.000 | 44.617 | 1.000 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.000 | 0.485 | 1.000 |  |  |
| samples/mpeg-C008.heic | 720x1280 |  | 0.000 | 70.691 | 1.000 |  |  |
| samples/mpeg-C013.heic | 300x300 |  | 0.000 | 0.507 | 1.000 |  |  |
| samples/mpeg-C014.heic | 300x300 |  | 0.000 | 80.335 | 1.000 |  |  |
| samples/mpeg-C016.heic | 1280x720 |  | 0.000 | 0.513 | 1.000 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.000 | 0.453 | 1.000 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.000 | 0.498 | 1.000 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.000 | 0.513 | 1.000 |  |  |
| samples/samsung_hdr.heic | 3000x4000 |  | 0.000 | 0.046 | 1.000 |  |  |

## mfcap

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | 5712x4284 | Media Foundation P010 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 9, full; values as they are | 0.124 | 1.931 | 1.000 | 1.621, similar (similar, 1.612) | 1.639, similar (similar, 1.625) |
| cameras/IMG_3043.g420s.heic | 5712x4284 | Media Foundation P010 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.148 | 0.049 | 1.001 | 0.141, duplicate (duplicate, 0.207) | 0.160, duplicate (duplicate, 0.217) |
| cameras/IMG_3043.g420s8.heic | 5712x4284 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.031 | 0.052 | 1.000 | 0.185, duplicate (duplicate, 0.139) | 0.145, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | 5712x4284 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 9, full; values as they are | 0.118 | 1.925 | 1.000 | 1.621, similar (similar, 1.615) | 1.639, similar (similar, 1.629) |
| cameras/IMG_3043.g422pq-t.heic | 5712x4284 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 9, full; values as they are | 0.129 | 5.306 | 1.002 | 7.012, not matched (not matched, 7.012) | 6.976, not matched (not matched, 6.997) |
| cameras/IMG_3043.g422s-t.heic | 5712x4284 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.143 | 0.052 | 1.001 | 0.143, duplicate (duplicate, 0.206) | 0.157, duplicate (duplicate, 0.216) |
| cameras/IMG_3043.g422s.heic | 5712x4284 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.143 | 0.052 | 1.001 | 0.143, duplicate (duplicate, 0.206) | 0.157, duplicate (duplicate, 0.216) |
| cameras/IMG_3043.g444s.heic | 5712x4284 | Media Foundation Y410 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.145 | 0.038 | 1.001 | 0.140, duplicate (duplicate, 0.206) | 0.158, duplicate (duplicate, 0.217) |
| cameras/IMG_3043.i420s.heic | 3072x2304 | Media Foundation P010 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.138 | 0.049 | 1.000 | 0.139, duplicate (duplicate, 0.196) | 0.157, duplicate (duplicate, 0.207) |
| cameras/IMG_3043.i420s8-big.heic | 5712x4284 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.032 | 0.049 | 1.000 | 0.185, duplicate (duplicate, 0.137) | 0.142, duplicate (duplicate, 0.160) |
| cameras/IMG_3043.i420s8.heic | 3072x2304 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.029 | 0.051 | 1.000 | 0.181, duplicate (duplicate, 0.125) | 0.131, duplicate (duplicate, 0.148) |
| cameras/IMG_3043.i422s.heic | 3072x2304 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.140 | 0.051 | 1.000 | 0.142, duplicate (duplicate, 0.200) | 0.159, duplicate (duplicate, 0.211) |
| cameras/IMG_3043.i444s.heic | 3072x2304 | Media Foundation Y410 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.144 | 0.048 | 1.000 | 0.133, duplicate (duplicate, 0.201) | 0.153, duplicate (duplicate, 0.210) |
| cameras/IMG_3043.w420s8.heic | 5712x4284 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.031 | 0.047 | 1.001 | 0.186, duplicate (duplicate, 0.138) | 0.143, duplicate (duplicate, 0.161) |
| cameras/IMG_3043.w422s-t.heic | 5712x4284 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.146 | 0.051 | 1.001 | 0.143, duplicate (duplicate, 0.205) | 0.159, duplicate (duplicate, 0.216) |
| cameras/IMG_3044.g420hlg-t.heic | 4284x5712 | Media Foundation P010 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 9, full; values as they are | 0.124 | 3.107 | 1.001 | 3.025, similar (similar, 3.026) | 3.028, similar (similar, 3.035) |
| cameras/IMG_3044.g420s.heic | 4284x5712 | Media Foundation P010 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.144 | 0.071 | 1.001 | 0.093, duplicate (duplicate, 0.156) | 0.104, duplicate (duplicate, 0.166) |
| cameras/IMG_3044.g420s8.heic | 4284x5712 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.018 | 0.050 | 1.000 | 0.148, duplicate (duplicate, 0.107) | 0.119, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | 4284x5712 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 9, full; values as they are | 0.124 | 3.103 | 1.001 | 3.025, similar (similar, 3.022) | 3.029, similar (similar, 3.031) |
| cameras/IMG_3044.g422pq-t.heic | 4284x5712 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 9, full; values as they are | 0.137 | 5.098 | 1.002 | 6.491, not matched (not matched, 6.485) | 6.479, not matched (not matched, 6.482) |
| cameras/IMG_3044.g422s-t.heic | 4284x5712 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.141 | 0.066 | 1.001 | 0.091, duplicate (duplicate, 0.158) | 0.105, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.g422s.heic | 4284x5712 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.141 | 0.066 | 1.001 | 0.091, duplicate (duplicate, 0.158) | 0.105, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.g444s.heic | 4284x5712 | Media Foundation Y410 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.146 | 0.062 | 1.002 | 0.087, duplicate (duplicate, 0.159) | 0.104, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.i420s.heic | 2304x3072 | Media Foundation P010 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.151 | 0.072 | 1.002 | 0.113, duplicate (duplicate, 0.156) | 0.141, duplicate (duplicate, 0.161) |
| cameras/IMG_3044.i420s8-big.heic | 4284x5712 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.019 | 0.047 | 1.000 | 0.149, duplicate (duplicate, 0.107) | 0.117, duplicate (duplicate, 0.115) |
| cameras/IMG_3044.i420s8.heic | 2304x3072 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.021 | 0.048 | 1.000 | 0.148, duplicate (duplicate, 0.108) | 0.121, duplicate (duplicate, 0.124) |
| cameras/IMG_3044.i422s.heic | 2304x3072 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.152 | 0.061 | 1.001 | 0.121, duplicate (duplicate, 0.162) | 0.144, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.i444s.heic | 2304x3072 | Media Foundation Y410 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.145 | 0.064 | 1.002 | 0.083, duplicate (duplicate, 0.150) | 0.115, duplicate (duplicate, 0.159) |
| cameras/IMG_3044.w420s8.heic | 4284x5712 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.021 | 0.050 | 1.000 | 0.150, duplicate (duplicate, 0.110) | 0.118, duplicate (duplicate, 0.115) |
| cameras/IMG_3044.w422s-t.heic | 4284x5712 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.146 | 0.067 | 1.002 | 0.091, duplicate (duplicate, 0.158) | 0.105, duplicate (duplicate, 0.168) |
| cameras/IMG_3049.g420hlg-t.heic | 4284x5712 | Media Foundation P010 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 9, full; values as they are | 0.145 | 2.030 | 1.004 | 2.567, similar (similar, 2.554) | 2.540, similar (similar, 2.542) |
| cameras/IMG_3049.g420s.heic | 4284x5712 | Media Foundation P010 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.178 | 0.050 | 1.001 | 0.155, duplicate (duplicate, 0.208) | 0.150, duplicate (duplicate, 0.234) |
| cameras/IMG_3049.g420s8.heic | 4284x5712 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.021 | 0.046 | 1.000 | 0.194, duplicate (duplicate, 0.135) | 0.163, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | 4284x5712 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 9, full; values as they are | 0.152 | 2.032 | 1.004 | 2.570, similar (similar, 2.554) | 2.543, similar (similar, 2.542) |
| cameras/IMG_3049.g422pq-t.heic | 4284x5712 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 9, full; values as they are | 0.122 | 2.888 | 0.996 | 3.741, not matched (not matched, 3.728) | 3.746, not matched (not matched, 3.723) |
| cameras/IMG_3049.g422s-t.heic | 4284x5712 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.178 | 0.054 | 1.001 | 0.154, duplicate (duplicate, 0.207) | 0.144, duplicate (duplicate, 0.233) |
| cameras/IMG_3049.g422s.heic | 4284x5712 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.178 | 0.054 | 1.001 | 0.154, duplicate (duplicate, 0.207) | 0.144, duplicate (duplicate, 0.233) |
| cameras/IMG_3049.g444s.heic | 4284x5712 | Media Foundation Y410 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.176 | 0.052 | 1.001 | 0.152, duplicate (duplicate, 0.212) | 0.154, duplicate (duplicate, 0.239) |
| cameras/IMG_3049.i420s.heic | 2304x3072 | Media Foundation P010 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.182 | 0.052 | 1.001 | 0.163, duplicate (duplicate, 0.208) | 0.151, duplicate (duplicate, 0.230) |
| cameras/IMG_3049.i420s8.heic | 2304x3072 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.028 | 0.041 | 1.000 | 0.205, duplicate (duplicate, 0.129) | 0.149, duplicate (duplicate, 0.156) |
| cameras/IMG_3049.i422s.heic | 2304x3072 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.184 | 0.051 | 1.001 | 0.181, duplicate (duplicate, 0.219) | 0.166, duplicate (duplicate, 0.239) |
| cameras/IMG_3049.i444s.heic | 2304x3072 | Media Foundation Y410 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.193 | 0.052 | 1.000 | 0.166, duplicate (duplicate, 0.213) | 0.152, duplicate (duplicate, 0.239) |
| cameras/IMG_3137.g420hlg-t.heic | 4284x5712 | Media Foundation P010 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 9, full; values as they are | 0.124 | 2.493 | 1.003 | 1.991, similar (similar, 1.962) | 1.988, similar (similar, 1.967) |
| cameras/IMG_3137.g420s.heic | 4284x5712 | Media Foundation P010 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.145 | 0.087 | 1.002 | 0.132, duplicate (duplicate, 0.142) | 0.107, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g420s8.heic | 4284x5712 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.013 | 0.036 | 1.000 | 0.227, duplicate (duplicate, 0.152) | 0.154, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | 4284x5712 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 9, full; values as they are | 0.128 | 2.490 | 1.004 | 1.993, similar (similar, 1.962) | 1.989, similar (similar, 1.966) |
| cameras/IMG_3137.g422pq-t.heic | 4284x5712 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 9, full; values as they are | 0.117 | 4.892 | 1.000 | 6.631, not matched (not matched, 6.625) | 6.617, not matched (not matched, 6.624) |
| cameras/IMG_3137.g422s-t.heic | 4284x5712 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.145 | 0.089 | 1.003 | 0.132, duplicate (duplicate, 0.142) | 0.106, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g422s.heic | 4284x5712 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.145 | 0.089 | 1.003 | 0.132, duplicate (duplicate, 0.142) | 0.106, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g444s.heic | 4284x5712 | Media Foundation Y410 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.148 | 0.085 | 1.002 | 0.132, duplicate (duplicate, 0.142) | 0.113, duplicate (duplicate, 0.138) |
| cameras/IMG_3137.i420s.heic | 2304x3072 | Media Foundation P010 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.151 | 0.087 | 1.002 | 0.118, duplicate (duplicate, 0.143) | 0.134, duplicate (duplicate, 0.134) |
| cameras/IMG_3137.i420s8.heic | 2304x3072 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.010 | 0.031 | 1.000 | 0.217, duplicate (duplicate, 0.143) | 0.150, duplicate (duplicate, 0.154) |
| cameras/IMG_3137.i422s.heic | 2304x3072 | Media Foundation Y210 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.146 | 0.094 | 1.001 | 0.126, duplicate (duplicate, 0.145) | 0.127, duplicate (duplicate, 0.136) |
| cameras/IMG_3137.i444s.heic | 2304x3072 | Media Foundation Y410 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix 5, full; values as they are | 0.148 | 0.093 | 1.002 | 0.115, duplicate (duplicate, 0.142) | 0.128, duplicate (duplicate, 0.133) |
| samples/cts-heifimage_10bit.heic | 4096x3072 | Media Foundation P010 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix none: BT.601, full; v4.0, intent 0, para 3 g=2.4000 a=0.9479 b=0.0521 c=0.0774 d=0.0405, to sRGB [1.225 -0.225 0.000 -0.042 1.042 0.000 -0.020 -0.079 1.098]; outside sRGB 25.03 % | 0.147 | 0.032 | 1.002 |  |  |
| samples/cts-heifwriter_input.heic | 1920x1080 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix none: BT.601, full; values as they are | 0.382 | 12.914 | 0.735 |  |  |
| samples/mpeg-C002.heic | 1280x720 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix none: BT.601, full; values as they are | 0.258 | 0.463 | 0.734 |  |  |
| samples/mpeg-C005.heic | 128x72 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix none: BT.601, full; values as they are | 0.404 | 1.106 | 0.741 |  |  |
| samples/mpeg-C006.heic | 1280x720 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix none: BT.601, full; values as they are | 0.258 | 41.084 | 0.734 |  |  |
| samples/mpeg-C007.heic | 2560x1440 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix none: BT.601, full; values as they are | 0.249 | 0.459 | 0.734 |  |  |
| samples/mpeg-C008.heic | **no**: InvalidOperationException: Sequence contains no matching element | | | | | | |
| samples/mpeg-C013.heic | 1280x720 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix none: BT.601, full; values as they are | 74.483 | 74.468 | 0.744 |  |  |
| samples/mpeg-C014.heic | **no**: InvalidOperationException: Sequence contains no matching element | | | | | | |
| samples/mpeg-C016.heic | 1280x720 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix none: BT.601, full; values as they are | 0.258 | 0.463 | 0.734 |  |  |
| samples/mpeg-C022.heic | 1440x960 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix none: BT.601, full; values as they are | 0.268 | 0.444 | 0.734 |  |  |
| samples/mpeg-C023.heic | 1280x720 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix none: BT.601, full; values as they are | 0.262 | 0.478 | 0.732 |  |  |
| samples/mpeg-C024.heic | 1280x720 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix none: BT.601, full; values as they are | 0.258 | 0.463 | 0.734 |  |  |
| samples/samsung_hdr.heic | 3000x4000 | Media Foundation NV12 (offers NV12,IYUV,P010,AYUV,YUY2,Y210,Y410); matrix none: BT.601, full; v4.3, intent 0, para 3 g=2.4000 a=0.9479 b=0.0521 c=0.0774 d=0.0405, to sRGB [1.225 -0.225 0.000 -0.042 1.042 -0.000 -0.020 -0.079 1.099]; outside sRGB 4.43 % | 0.146 | 0.153 | 0.999 |  |  |

## mfown

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | 5712x4284 |  | 0.590 | 2.036 | 1.045 | 1.628, similar (similar, 1.612) | 1.636, similar (similar, 1.625) |
| cameras/IMG_3043.g420s.heic | 5712x4284 |  | 0.262 | 0.258 | 1.006 | 0.253, duplicate (duplicate, 0.207) | 0.251, duplicate (duplicate, 0.217) |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.031 | 0.052 | 1.000 | 0.142, duplicate (duplicate, 0.139) | 0.145, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3043.g422pq-t.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3043.g422s-t.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3043.g422s.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3043.g444s.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3043.i420s.heic | 3072x2304 |  | 0.269 | 0.258 | 1.006 | 0.253, duplicate (duplicate, 0.196) | 0.250, duplicate (duplicate, 0.207) |
| cameras/IMG_3043.i420s8-big.heic | 5712x4284 |  | 0.032 | 0.049 | 1.000 | 0.139, duplicate (duplicate, 0.137) | 0.142, duplicate (duplicate, 0.160) |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.029 | 0.051 | 1.000 | 0.134, duplicate (duplicate, 0.125) | 0.131, duplicate (duplicate, 0.148) |
| cameras/IMG_3043.i422s.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3043.i444s.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3043.w420s8.heic | 5712x4284 |  | 0.031 | 0.047 | 1.001 | 0.140, duplicate (duplicate, 0.138) | 0.143, duplicate (duplicate, 0.161) |
| cameras/IMG_3043.w422s-t.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3044.g420hlg-t.heic | 4284x5712 |  | 0.827 | 3.143 | 1.017 | 3.158, similar (similar, 3.026) | 3.161, similar (similar, 3.035) |
| cameras/IMG_3044.g420s.heic | 4284x5712 |  | 0.250 | 0.263 | 1.007 | 0.258, duplicate (duplicate, 0.156) | 0.252, duplicate (duplicate, 0.166) |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.018 | 0.050 | 1.000 | 0.100, duplicate (duplicate, 0.107) | 0.119, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3044.g422pq-t.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3044.g422s-t.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3044.g422s.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3044.g444s.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3044.i420s.heic | 2304x3072 |  | 0.256 | 0.266 | 1.007 | 0.269, duplicate (duplicate, 0.156) | 0.264, duplicate (duplicate, 0.161) |
| cameras/IMG_3044.i420s8-big.heic | 4284x5712 |  | 0.019 | 0.047 | 1.000 | 0.098, duplicate (duplicate, 0.107) | 0.117, duplicate (duplicate, 0.115) |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 0.021 | 0.048 | 1.000 | 0.107, duplicate (duplicate, 0.108) | 0.121, duplicate (duplicate, 0.124) |
| cameras/IMG_3044.i422s.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3044.i444s.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3044.w420s8.heic | 4284x5712 |  | 0.021 | 0.050 | 1.000 | 0.101, duplicate (duplicate, 0.110) | 0.118, duplicate (duplicate, 0.115) |
| cameras/IMG_3044.w422s-t.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3049.g420hlg-t.heic | 4284x5712 |  | 1.872 | 1.732 | 1.008 | 2.524, similar (similar, 2.554) | 2.518, similar (similar, 2.542) |
| cameras/IMG_3049.g420s.heic | 4284x5712 |  | 0.257 | 0.252 | 1.006 | 0.237, duplicate (duplicate, 0.208) | 0.237, duplicate (duplicate, 0.234) |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.021 | 0.046 | 1.000 | 0.149, duplicate (duplicate, 0.135) | 0.163, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3049.g422pq-t.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3049.g422s-t.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3049.g422s.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3049.g444s.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3049.i420s.heic | 2304x3072 |  | 0.258 | 0.250 | 1.007 | 0.242, duplicate (duplicate, 0.208) | 0.241, duplicate (duplicate, 0.230) |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 0.028 | 0.041 | 1.000 | 0.139, duplicate (duplicate, 0.129) | 0.149, duplicate (duplicate, 0.156) |
| cameras/IMG_3049.i422s.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3049.i444s.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3137.g420hlg-t.heic | 4284x5712 |  | 0.728 | 2.872 | 0.992 | 2.320, similar (similar, 1.962) | 2.324, similar (similar, 1.967) |
| cameras/IMG_3137.g420s.heic | 4284x5712 |  | 0.242 | 0.258 | 1.008 | 0.261, duplicate (duplicate, 0.142) | 0.254, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.013 | 0.036 | 1.000 | 0.148, duplicate (duplicate, 0.152) | 0.154, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3137.g422pq-t.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3137.g422s-t.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3137.g422s.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3137.g444s.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3137.i420s.heic | 2304x3072 |  | 0.236 | 0.255 | 1.007 | 0.266, duplicate (duplicate, 0.143) | 0.259, duplicate (duplicate, 0.134) |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.010 | 0.031 | 1.000 | 0.142, duplicate (duplicate, 0.143) | 0.150, duplicate (duplicate, 0.154) |
| cameras/IMG_3137.i422s.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| cameras/IMG_3137.i444s.heic | **no**: SharpGenException: HRESULT: [0xC00D36B9], Module: [Vortice.MediaFoundation], ApiCode: [MF_E_NO_MORE_TYPES/NoMoreTypes], Message: [An object ran out of media types to suggest therefore the requested chain of streaming objects cannot be completed.] | | | | | | |
| samples/cts-heifimage_10bit.heic | 4096x3072 | Media Foundation; v4.0, intent 0, para 3 g=2.4000 a=0.9479 b=0.0521 c=0.0774 d=0.0405, to sRGB [1.225 -0.225 0.000 -0.042 1.042 0.000 -0.020 -0.079 1.098]; outside sRGB 26.95 % | 0.242 | 0.259 | 1.007 |  |  |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 0.382 | 12.914 | 0.735 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.258 | 0.463 | 0.734 |  |  |
| samples/mpeg-C005.heic | 128x72 |  | 0.404 | 1.106 | 0.741 |  |  |
| samples/mpeg-C006.heic | 1280x720 |  | 0.258 | 41.084 | 0.734 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.249 | 0.459 | 0.734 |  |  |
| samples/mpeg-C008.heic | **no**: InvalidOperationException: Sequence contains no matching element | | | | | | |
| samples/mpeg-C013.heic | 1280x720 |  | 74.483 | 74.468 | 0.744 |  |  |
| samples/mpeg-C014.heic | **no**: InvalidOperationException: Sequence contains no matching element | | | | | | |
| samples/mpeg-C016.heic | 1280x720 |  | 0.258 | 0.463 | 0.734 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.268 | 0.444 | 0.734 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.262 | 0.478 | 0.732 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.258 | 0.463 | 0.734 |  |  |
| samples/samsung_hdr.heic | 3000x4000 | Media Foundation; v4.3, intent 0, para 3 g=2.4000 a=0.9479 b=0.0521 c=0.0774 d=0.0405, to sRGB [1.225 -0.225 0.000 -0.042 1.042 -0.000 -0.020 -0.079 1.099]; outside sRGB 4.46 % | 0.018 | 0.046 | 1.000 |  |  |

## wic

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | 5712x4284 |  | 3.125 | 2.557 | 0.617 | 2.351, similar (similar, 1.612) | 2.345, similar (similar, 1.625) |
| cameras/IMG_3043.g420s.heic | 5712x4284 |  | 0.293 | 0.279 | 0.999 | 0.300, duplicate (duplicate, 0.207) | 0.303, duplicate (duplicate, 0.217) |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.237 | 0.233 | 1.001 | 0.262, duplicate (duplicate, 0.139) | 0.300, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | 5712x4284 |  | 3.131 | 2.556 | 0.617 | 2.357, similar (similar, 1.615) | 2.352, similar (similar, 1.629) |
| cameras/IMG_3043.g422pq-t.heic | 5712x4284 |  | 7.512 | 2.337 | 4.414 | 1.871, similar (not matched, 7.012) **differs** | 1.875, similar (not matched, 6.997) **differs** |
| cameras/IMG_3043.g422s-t.heic | 5712x4284 |  | 0.293 | 0.281 | 0.999 | 0.301, duplicate (duplicate, 0.206) | 0.304, duplicate (duplicate, 0.216) |
| cameras/IMG_3043.g422s.heic | 5712x4284 |  | 0.293 | 0.281 | 0.999 | 0.301, duplicate (duplicate, 0.206) | 0.304, duplicate (duplicate, 0.216) |
| cameras/IMG_3043.g444s.heic | 5712x4284 |  | 0.156 | 0.056 | 1.001 | 0.281, duplicate (duplicate, 0.206) | 0.230, duplicate (duplicate, 0.217) |
| cameras/IMG_3043.i420s.heic | 3072x2304 |  | 0.295 | 0.284 | 1.000 | 0.300, duplicate (duplicate, 0.196) | 0.309, duplicate (duplicate, 0.207) |
| cameras/IMG_3043.i420s8-big.heic | 5712x4284 |  | 0.922 | 0.920 | 0.998 | 0.879, similar (duplicate, 0.137) **differs** | 0.883, similar (duplicate, 0.160) **differs** |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.930 | 0.930 | 0.998 | 0.875, similar (duplicate, 0.125) **differs** | 0.881, similar (duplicate, 0.148) **differs** |
| cameras/IMG_3043.i422s.heic | 3072x2304 |  | 0.292 | 0.284 | 0.999 | 0.302, duplicate (duplicate, 0.200) | 0.313, duplicate (duplicate, 0.211) |
| cameras/IMG_3043.i444s.heic | 3072x2304 |  | 0.156 | 0.068 | 1.000 | 0.286, duplicate (duplicate, 0.201) | 0.232, duplicate (duplicate, 0.210) |
| cameras/IMG_3043.w420s8.heic | 5712x4284 |  | 0.230 | 0.227 | 1.002 | 0.257, duplicate (duplicate, 0.138) | 0.297, duplicate (duplicate, 0.161) |
| cameras/IMG_3043.w422s-t.heic | 5712x4284 |  | 0.293 | 0.281 | 1.000 | 0.301, duplicate (duplicate, 0.205) | 0.305, duplicate (duplicate, 0.216) |
| cameras/IMG_3044.g420hlg-t.heic | 4284x5712 |  | 3.526 | 2.412 | 0.387 | 2.500, similar (similar, 3.026) | 2.499, similar (similar, 3.035) |
| cameras/IMG_3044.g420s.heic | 4284x5712 |  | 0.292 | 0.283 | 0.999 | 0.724, similar (duplicate, 0.156) **differs** | 0.690, similar (duplicate, 0.166) **differs** |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.208 | 0.195 | 0.999 | 0.706, similar (duplicate, 0.107) **differs** | 0.693, similar (duplicate, 0.116) **differs** |
| cameras/IMG_3044.g422hlg-t.heic | 4284x5712 |  | 3.528 | 2.415 | 0.387 | 2.502, similar (similar, 3.022) | 2.503, similar (similar, 3.031) |
| cameras/IMG_3044.g422pq-t.heic | 4284x5712 |  | 6.886 | 2.178 | 2.456 | 2.068, similar (not matched, 6.485) **differs** | 2.072, similar (not matched, 6.482) **differs** |
| cameras/IMG_3044.g422s-t.heic | 4284x5712 |  | 0.295 | 0.285 | 0.999 | 0.730, similar (duplicate, 0.158) **differs** | 0.696, similar (duplicate, 0.168) **differs** |
| cameras/IMG_3044.g422s.heic | 4284x5712 |  | 0.295 | 0.285 | 0.999 | 0.730, similar (duplicate, 0.158) **differs** | 0.696, similar (duplicate, 0.168) **differs** |
| cameras/IMG_3044.g444s.heic | 4284x5712 |  | 0.184 | 0.116 | 1.000 | 0.690, similar (duplicate, 0.159) **differs** | 0.673, similar (duplicate, 0.168) **differs** |
| cameras/IMG_3044.i420s.heic | 2304x3072 |  | 0.291 | 0.280 | 0.998 | 0.710, similar (duplicate, 0.156) **differs** | 0.681, similar (duplicate, 0.161) **differs** |
| cameras/IMG_3044.i420s8-big.heic | 4284x5712 |  | 2.381 | 2.371 | 0.989 | 2.098, similar (duplicate, 0.107) **differs** | 2.094, similar (duplicate, 0.115) **differs** |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 2.378 | 2.358 | 0.989 | 2.103, similar (duplicate, 0.108) **differs** | 2.099, similar (duplicate, 0.124) **differs** |
| cameras/IMG_3044.i422s.heic | 2304x3072 |  | 0.291 | 0.277 | 0.999 | 0.722, similar (duplicate, 0.162) **differs** | 0.690, similar (duplicate, 0.168) **differs** |
| cameras/IMG_3044.i444s.heic | 2304x3072 |  | 0.182 | 0.111 | 1.001 | 0.692, similar (duplicate, 0.150) **differs** | 0.674, similar (duplicate, 0.159) **differs** |
| cameras/IMG_3044.w420s8.heic | 4284x5712 |  | 0.194 | 0.184 | 0.999 | 0.710, similar (duplicate, 0.110) **differs** | 0.697, similar (duplicate, 0.115) **differs** |
| cameras/IMG_3044.w422s-t.heic | 4284x5712 |  | 0.291 | 0.287 | 0.999 | 0.729, similar (duplicate, 0.158) **differs** | 0.696, similar (duplicate, 0.168) **differs** |
| cameras/IMG_3049.g420hlg-t.heic | 4284x5712 |  | 1.981 | 1.880 | 0.295 | 1.701, similar (similar, 2.554) | 1.709, similar (similar, 2.542) |
| cameras/IMG_3049.g420s.heic | 4284x5712 |  | 0.282 | 0.280 | 0.996 | 0.843, similar (duplicate, 0.208) **differs** | 0.811, similar (duplicate, 0.234) **differs** |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.248 | 0.252 | 1.000 | 0.829, similar (duplicate, 0.135) **differs** | 0.816, similar (duplicate, 0.165) **differs** |
| cameras/IMG_3049.g422hlg-t.heic | 4284x5712 |  | 1.969 | 1.865 | 0.293 | 1.681, similar (similar, 2.554) | 1.690, similar (similar, 2.542) |
| cameras/IMG_3049.g422pq-t.heic | 4284x5712 |  | 4.360 | 1.904 | 3.576 | 1.324, similar (not matched, 3.728) **differs** | 1.335, similar (not matched, 3.723) **differs** |
| cameras/IMG_3049.g422s-t.heic | 4284x5712 |  | 0.286 | 0.280 | 0.997 | 0.842, similar (duplicate, 0.207) **differs** | 0.806, similar (duplicate, 0.233) **differs** |
| cameras/IMG_3049.g422s.heic | 4284x5712 |  | 0.286 | 0.280 | 0.997 | 0.842, similar (duplicate, 0.207) **differs** | 0.806, similar (duplicate, 0.233) **differs** |
| cameras/IMG_3049.g444s.heic | 4284x5712 |  | 0.190 | 0.076 | 0.998 | 0.826, similar (duplicate, 0.212) **differs** | 0.797, similar (duplicate, 0.239) **differs** |
| cameras/IMG_3049.i420s.heic | 2304x3072 |  | 0.279 | 0.272 | 0.996 | 0.844, similar (duplicate, 0.208) **differs** | 0.810, similar (duplicate, 0.230) **differs** |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 4.567 | 4.573 | 0.906 | 3.880, similar (duplicate, 0.129) **differs** | 3.915, similar (duplicate, 0.156) **differs** |
| cameras/IMG_3049.i422s.heic | 2304x3072 |  | 0.284 | 0.277 | 0.998 | 0.845, similar (duplicate, 0.219) **differs** | 0.808, similar (duplicate, 0.239) **differs** |
| cameras/IMG_3049.i444s.heic | 2304x3072 |  | 0.209 | 0.075 | 0.998 | 0.827, similar (duplicate, 0.213) **differs** | 0.795, similar (duplicate, 0.239) **differs** |
| cameras/IMG_3137.g420hlg-t.heic | 4284x5712 |  | 2.943 | 1.859 | 0.273 | 1.862, similar (similar, 1.962) | 1.849, similar (similar, 1.967) |
| cameras/IMG_3137.g420s.heic | 4284x5712 |  | 0.291 | 0.277 | 0.999 | 0.257, duplicate (duplicate, 0.142) | 0.252, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.262 | 0.251 | 1.000 | 0.302, duplicate (duplicate, 0.152) | 0.335, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | 4284x5712 |  | 2.945 | 1.858 | 0.273 | 1.867, similar (similar, 1.962) | 1.853, similar (similar, 1.966) |
| cameras/IMG_3137.g422pq-t.heic | 4284x5712 |  | 6.444 | 1.951 | 3.125 | 1.708, similar (not matched, 6.625) **differs** | 1.701, similar (not matched, 6.624) **differs** |
| cameras/IMG_3137.g422s-t.heic | 4284x5712 |  | 0.291 | 0.276 | 1.000 | 0.257, duplicate (duplicate, 0.142) | 0.252, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g422s.heic | 4284x5712 |  | 0.291 | 0.276 | 1.000 | 0.257, duplicate (duplicate, 0.142) | 0.252, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g444s.heic | 4284x5712 |  | 0.145 | 0.085 | 1.002 | 0.267, duplicate (duplicate, 0.142) | 0.231, duplicate (duplicate, 0.138) |
| cameras/IMG_3137.i420s.heic | 2304x3072 |  | 0.289 | 0.276 | 1.000 | 0.258, duplicate (duplicate, 0.143) | 0.254, duplicate (duplicate, 0.134) |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.721 | 0.727 | 1.007 | 0.819, similar (duplicate, 0.143) **differs** | 0.816, similar (duplicate, 0.154) **differs** |
| cameras/IMG_3137.i422s.heic | 2304x3072 |  | 0.285 | 0.274 | 0.998 | 0.259, duplicate (duplicate, 0.145) | 0.257, duplicate (duplicate, 0.136) |
| cameras/IMG_3137.i444s.heic | 2304x3072 |  | 0.149 | 0.094 | 1.002 | 0.264, duplicate (duplicate, 0.142) | 0.234, duplicate (duplicate, 0.133) |
| samples/cts-heifimage_10bit.heic | 4096x3072 |  | 0.369 | 0.388 | 0.980 |  |  |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 1.215 | 13.579 | 0.992 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.522 | 0.226 | 0.992 |  |  |
| samples/mpeg-C005.heic | 128x72 |  | 0.605 | 1.052 | 0.993 |  |  |
| samples/mpeg-C006.heic | 1280x720 |  | 0.522 | 44.664 | 0.992 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.207 | 0.477 | 0.994 |  |  |
| samples/mpeg-C008.heic | 720x1280 |  | 0.532 | 70.745 | 0.991 |  |  |
| samples/mpeg-C013.heic | 300x300 |  | 0.597 | 0.255 | 0.993 |  |  |
| samples/mpeg-C014.heic | 300x300 |  | 0.601 | 80.312 | 0.992 |  |  |
| samples/mpeg-C016.heic | 1280x720 |  | 0.522 | 0.226 | 0.992 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.196 | 0.458 | 0.991 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.491 | 0.232 | 0.991 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.522 | 0.226 | 0.992 |  |  |
| samples/samsung_hdr.heic | 3000x4000 |  | 0.405 | 0.404 | 1.004 |  |  |

## wicown

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | 5712x4284 |  | 3.125 | 2.557 | 0.617 | 2.350, similar (similar, 1.612) | 2.340, similar (similar, 1.625) |
| cameras/IMG_3043.g420s.heic | 5712x4284 |  | 0.293 | 0.279 | 0.999 | 0.271, duplicate (duplicate, 0.207) | 0.267, duplicate (duplicate, 0.217) |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.237 | 0.233 | 1.001 | 0.158, duplicate (duplicate, 0.139) | 0.264, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | 5712x4284 |  | 3.131 | 2.556 | 0.617 | 2.356, similar (similar, 1.615) | 2.347, similar (similar, 1.629) |
| cameras/IMG_3043.g422pq-t.heic | 5712x4284 |  | 7.512 | 2.337 | 4.414 | 1.943, similar (not matched, 7.012) **differs** | 1.949, similar (not matched, 6.997) **differs** |
| cameras/IMG_3043.g422s-t.heic | 5712x4284 |  | 0.293 | 0.281 | 0.999 | 0.269, duplicate (duplicate, 0.206) | 0.268, duplicate (duplicate, 0.216) |
| cameras/IMG_3043.g422s.heic | 5712x4284 |  | 0.293 | 0.281 | 0.999 | 0.269, duplicate (duplicate, 0.206) | 0.268, duplicate (duplicate, 0.216) |
| cameras/IMG_3043.g444s.heic | 5712x4284 |  | 0.156 | 0.056 | 1.001 | 0.231, duplicate (duplicate, 0.206) | 0.156, duplicate (duplicate, 0.217) |
| cameras/IMG_3043.i420s.heic | 3072x2304 |  | 0.295 | 0.284 | 1.000 | 0.269, duplicate (duplicate, 0.196) | 0.272, duplicate (duplicate, 0.207) |
| cameras/IMG_3043.i420s8-big.heic | 5712x4284 |  | 0.922 | 0.920 | 0.998 | 0.933, similar (duplicate, 0.137) **differs** | 0.931, similar (duplicate, 0.160) **differs** |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.930 | 0.930 | 0.998 | 0.930, similar (duplicate, 0.125) **differs** | 0.933, similar (duplicate, 0.148) **differs** |
| cameras/IMG_3043.i422s.heic | 3072x2304 |  | 0.292 | 0.284 | 0.999 | 0.272, duplicate (duplicate, 0.200) | 0.272, duplicate (duplicate, 0.211) |
| cameras/IMG_3043.i444s.heic | 3072x2304 |  | 0.156 | 0.068 | 1.000 | 0.236, duplicate (duplicate, 0.201) | 0.148, duplicate (duplicate, 0.210) |
| cameras/IMG_3043.w420s8.heic | 5712x4284 |  | 0.230 | 0.227 | 1.002 | 0.151, duplicate (duplicate, 0.138) | 0.258, duplicate (duplicate, 0.161) |
| cameras/IMG_3043.w422s-t.heic | 5712x4284 |  | 0.293 | 0.281 | 1.000 | 0.271, duplicate (duplicate, 0.205) | 0.270, duplicate (duplicate, 0.216) |
| cameras/IMG_3044.g420hlg-t.heic | 4284x5712 |  | 3.526 | 2.412 | 0.387 | 2.822, not matched (similar, 3.026) **differs** | 2.816, not matched (similar, 3.035) **differs** |
| cameras/IMG_3044.g420s.heic | 4284x5712 |  | 0.292 | 0.283 | 0.999 | 0.251, duplicate (duplicate, 0.156) | 0.284, duplicate (duplicate, 0.166) |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.208 | 0.195 | 0.999 | 0.140, duplicate (duplicate, 0.107) | 0.241, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | 4284x5712 |  | 3.528 | 2.415 | 0.387 | 2.824, not matched (similar, 3.022) **differs** | 2.818, not matched (similar, 3.031) **differs** |
| cameras/IMG_3044.g422pq-t.heic | 4284x5712 |  | 6.886 | 2.178 | 2.456 | 2.096, similar (not matched, 6.485) **differs** | 2.096, similar (not matched, 6.482) **differs** |
| cameras/IMG_3044.g422s-t.heic | 4284x5712 |  | 0.295 | 0.285 | 0.999 | 0.251, duplicate (duplicate, 0.158) | 0.285, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.g422s.heic | 4284x5712 |  | 0.295 | 0.285 | 0.999 | 0.251, duplicate (duplicate, 0.158) | 0.285, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.g444s.heic | 4284x5712 |  | 0.184 | 0.116 | 1.000 | 0.232, duplicate (duplicate, 0.159) | 0.145, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.i420s.heic | 2304x3072 |  | 0.291 | 0.280 | 0.998 | 0.244, duplicate (duplicate, 0.156) | 0.287, duplicate (duplicate, 0.161) |
| cameras/IMG_3044.i420s8-big.heic | 4284x5712 |  | 2.381 | 2.371 | 0.989 | 2.344, similar (duplicate, 0.107) **differs** | 2.353, similar (duplicate, 0.115) **differs** |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 2.378 | 2.358 | 0.989 | 2.345, similar (duplicate, 0.108) **differs** | 2.355, similar (duplicate, 0.124) **differs** |
| cameras/IMG_3044.i422s.heic | 2304x3072 |  | 0.291 | 0.277 | 0.999 | 0.237, duplicate (duplicate, 0.162) | 0.285, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.i444s.heic | 2304x3072 |  | 0.182 | 0.111 | 1.001 | 0.237, duplicate (duplicate, 0.150) | 0.158, duplicate (duplicate, 0.159) |
| cameras/IMG_3044.w420s8.heic | 4284x5712 |  | 0.194 | 0.184 | 0.999 | 0.129, duplicate (duplicate, 0.110) | 0.227, duplicate (duplicate, 0.115) |
| cameras/IMG_3044.w422s-t.heic | 4284x5712 |  | 0.291 | 0.287 | 0.999 | 0.251, duplicate (duplicate, 0.158) | 0.286, duplicate (duplicate, 0.168) |
| cameras/IMG_3049.g420hlg-t.heic | 4284x5712 |  | 1.981 | 1.880 | 0.295 | 1.902, similar (similar, 2.554) | 1.894, similar (similar, 2.542) |
| cameras/IMG_3049.g420s.heic | 4284x5712 |  | 0.282 | 0.280 | 0.996 | 0.257, duplicate (duplicate, 0.208) | 0.281, duplicate (duplicate, 0.234) |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.248 | 0.252 | 1.000 | 0.180, duplicate (duplicate, 0.135) | 0.274, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | 4284x5712 |  | 1.969 | 1.865 | 0.293 | 1.885, similar (similar, 2.554) | 1.877, similar (similar, 2.542) |
| cameras/IMG_3049.g422pq-t.heic | 4284x5712 |  | 4.360 | 1.904 | 3.576 | 1.268, similar (not matched, 3.728) **differs** | 1.299, similar (not matched, 3.723) **differs** |
| cameras/IMG_3049.g422s-t.heic | 4284x5712 |  | 0.286 | 0.280 | 0.997 | 0.259, duplicate (duplicate, 0.207) | 0.280, duplicate (duplicate, 0.233) |
| cameras/IMG_3049.g422s.heic | 4284x5712 |  | 0.286 | 0.280 | 0.997 | 0.259, duplicate (duplicate, 0.207) | 0.280, duplicate (duplicate, 0.233) |
| cameras/IMG_3049.g444s.heic | 4284x5712 |  | 0.190 | 0.076 | 0.998 | 0.235, duplicate (duplicate, 0.212) | 0.146, duplicate (duplicate, 0.239) |
| cameras/IMG_3049.i420s.heic | 2304x3072 |  | 0.279 | 0.272 | 0.996 | 0.254, duplicate (duplicate, 0.208) | 0.274, duplicate (duplicate, 0.230) |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 4.567 | 4.573 | 0.906 | 4.585, similar (duplicate, 0.129) **differs** | 4.585, similar (duplicate, 0.156) **differs** |
| cameras/IMG_3049.i422s.heic | 2304x3072 |  | 0.284 | 0.277 | 0.998 | 0.249, duplicate (duplicate, 0.219) | 0.268, duplicate (duplicate, 0.239) |
| cameras/IMG_3049.i444s.heic | 2304x3072 |  | 0.209 | 0.075 | 0.998 | 0.241, duplicate (duplicate, 0.213) | 0.141, duplicate (duplicate, 0.239) |
| cameras/IMG_3137.g420hlg-t.heic | 4284x5712 |  | 2.943 | 1.859 | 0.273 | 1.897, similar (similar, 1.962) | 1.883, similar (similar, 1.967) |
| cameras/IMG_3137.g420s.heic | 4284x5712 |  | 0.291 | 0.277 | 0.999 | 0.230, duplicate (duplicate, 0.142) | 0.287, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.262 | 0.251 | 1.000 | 0.185, duplicate (duplicate, 0.152) | 0.268, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | 4284x5712 |  | 2.945 | 1.858 | 0.273 | 1.901, similar (similar, 1.962) | 1.888, similar (similar, 1.966) |
| cameras/IMG_3137.g422pq-t.heic | 4284x5712 |  | 6.444 | 1.951 | 3.125 | 1.736, similar (not matched, 6.625) **differs** | 1.740, similar (not matched, 6.624) **differs** |
| cameras/IMG_3137.g422s-t.heic | 4284x5712 |  | 0.291 | 0.276 | 1.000 | 0.228, duplicate (duplicate, 0.142) | 0.287, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g422s.heic | 4284x5712 |  | 0.291 | 0.276 | 1.000 | 0.228, duplicate (duplicate, 0.142) | 0.287, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g444s.heic | 4284x5712 |  | 0.145 | 0.085 | 1.002 | 0.247, duplicate (duplicate, 0.142) | 0.111, duplicate (duplicate, 0.138) |
| cameras/IMG_3137.i420s.heic | 2304x3072 |  | 0.289 | 0.276 | 1.000 | 0.223, duplicate (duplicate, 0.143) | 0.286, duplicate (duplicate, 0.134) |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.721 | 0.727 | 1.007 | 0.769, similar (duplicate, 0.143) **differs** | 0.761, similar (duplicate, 0.154) **differs** |
| cameras/IMG_3137.i422s.heic | 2304x3072 |  | 0.285 | 0.274 | 0.998 | 0.225, duplicate (duplicate, 0.145) | 0.285, duplicate (duplicate, 0.136) |
| cameras/IMG_3137.i444s.heic | 2304x3072 |  | 0.149 | 0.094 | 1.002 | 0.255, duplicate (duplicate, 0.142) | 0.129, duplicate (duplicate, 0.133) |
| samples/cts-heifimage_10bit.heic | 4096x3072 | v4.0, intent 0, para 3 g=2.4000 a=0.9479 b=0.0521 c=0.0774 d=0.0405, to sRGB [1.225 -0.225 0.000 -0.042 1.042 0.000 -0.020 -0.079 1.098]; outside sRGB 25.56 % | 0.291 | 0.276 | 0.995 |  |  |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 1.215 | 13.579 | 0.992 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.522 | 0.226 | 0.992 |  |  |
| samples/mpeg-C005.heic | 128x72 |  | 0.605 | 1.052 | 0.993 |  |  |
| samples/mpeg-C006.heic | 1280x720 |  | 0.522 | 44.664 | 0.992 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.207 | 0.477 | 0.994 |  |  |
| samples/mpeg-C008.heic | 720x1280 |  | 0.532 | 70.745 | 0.991 |  |  |
| samples/mpeg-C013.heic | 300x300 |  | 0.597 | 0.255 | 0.993 |  |  |
| samples/mpeg-C014.heic | 300x300 |  | 0.601 | 80.312 | 0.992 |  |  |
| samples/mpeg-C016.heic | 1280x720 |  | 0.522 | 0.226 | 0.992 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.196 | 0.458 | 0.991 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.491 | 0.232 | 0.991 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.522 | 0.226 | 0.992 |  |  |
| samples/samsung_hdr.heic | 3000x4000 | v4.3, intent 0, para 3 g=2.4000 a=0.9479 b=0.0521 c=0.0774 d=0.0405, to sRGB [1.225 -0.225 0.000 -0.042 1.042 -0.000 -0.020 -0.079 1.099]; outside sRGB 3.70 % | 0.308 | 0.303 | 1.000 |  |  |

## windows-adr

| File | Decoded | Note | Same file vs Magick.NET | vs ImageIO | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG |
|---|---|---|---|---|---|---|---|
| cameras/IMG_3043.g420hlg-t.heic | 5712x4284 |  | 3.125 | 2.557 | 0.617 | 2.348, similar (similar, 1.612) | 2.340, similar (similar, 1.625) |
| cameras/IMG_3043.g420s.heic | 5712x4284 |  | 0.293 | 0.279 | 0.999 | 0.270, duplicate (duplicate, 0.207) | 0.267, duplicate (duplicate, 0.217) |
| cameras/IMG_3043.g420s8.heic | 5712x4284 |  | 0.031 | 0.052 | 1.000 | 0.142, duplicate (duplicate, 0.139) | 0.145, duplicate (duplicate, 0.162) |
| cameras/IMG_3043.g422hlg-t.heic | 5712x4284 |  | 3.131 | 2.556 | 0.617 | 2.355, similar (similar, 1.615) | 2.347, similar (similar, 1.629) |
| cameras/IMG_3043.g422pq-t.heic | 5712x4284 |  | 7.512 | 2.337 | 4.414 | 1.949, similar (not matched, 7.012) **differs** | 1.949, similar (not matched, 6.997) **differs** |
| cameras/IMG_3043.g422s-t.heic | 5712x4284 |  | 0.293 | 0.281 | 0.999 | 0.269, duplicate (duplicate, 0.206) | 0.268, duplicate (duplicate, 0.216) |
| cameras/IMG_3043.g422s.heic | 5712x4284 |  | 0.293 | 0.281 | 0.999 | 0.269, duplicate (duplicate, 0.206) | 0.268, duplicate (duplicate, 0.216) |
| cameras/IMG_3043.g444s.heic | 5712x4284 |  | 0.156 | 0.056 | 1.001 | 0.151, duplicate (duplicate, 0.206) | 0.156, duplicate (duplicate, 0.217) |
| cameras/IMG_3043.i420s.heic | 3072x2304 |  | 0.295 | 0.284 | 1.000 | 0.273, duplicate (duplicate, 0.196) | 0.272, duplicate (duplicate, 0.207) |
| cameras/IMG_3043.i420s8-big.heic | 5712x4284 |  | 0.922 | 0.920 | 0.998 | 0.930, similar (duplicate, 0.137) **differs** | 0.931, similar (duplicate, 0.160) **differs** |
| cameras/IMG_3043.i420s8.heic | 3072x2304 |  | 0.930 | 0.930 | 0.998 | 0.932, similar (duplicate, 0.125) **differs** | 0.933, similar (duplicate, 0.148) **differs** |
| cameras/IMG_3043.i422s.heic | 3072x2304 |  | 0.292 | 0.284 | 0.999 | 0.275, duplicate (duplicate, 0.200) | 0.272, duplicate (duplicate, 0.211) |
| cameras/IMG_3043.i444s.heic | 3072x2304 |  | 0.156 | 0.068 | 1.000 | 0.139, duplicate (duplicate, 0.201) | 0.148, duplicate (duplicate, 0.210) |
| cameras/IMG_3043.w420s8.heic | 5712x4284 |  | 0.031 | 0.047 | 1.001 | 0.140, duplicate (duplicate, 0.138) | 0.143, duplicate (duplicate, 0.161) |
| cameras/IMG_3043.w422s-t.heic | 5712x4284 |  | 0.293 | 0.281 | 1.000 | 0.271, duplicate (duplicate, 0.205) | 0.270, duplicate (duplicate, 0.216) |
| cameras/IMG_3044.g420hlg-t.heic | 4284x5712 |  | 3.526 | 2.412 | 0.387 | 2.820, not matched (similar, 3.026) **differs** | 2.816, not matched (similar, 3.035) **differs** |
| cameras/IMG_3044.g420s.heic | 4284x5712 |  | 0.292 | 0.283 | 0.999 | 0.288, duplicate (duplicate, 0.156) | 0.284, duplicate (duplicate, 0.166) |
| cameras/IMG_3044.g420s8.heic | 4284x5712 |  | 0.018 | 0.050 | 1.000 | 0.100, duplicate (duplicate, 0.107) | 0.119, duplicate (duplicate, 0.116) |
| cameras/IMG_3044.g422hlg-t.heic | 4284x5712 |  | 3.528 | 2.415 | 0.387 | 2.821, not matched (similar, 3.022) **differs** | 2.818, not matched (similar, 3.031) **differs** |
| cameras/IMG_3044.g422pq-t.heic | 4284x5712 |  | 6.886 | 2.178 | 2.456 | 2.095, similar (not matched, 6.485) **differs** | 2.096, similar (not matched, 6.482) **differs** |
| cameras/IMG_3044.g422s-t.heic | 4284x5712 |  | 0.295 | 0.285 | 0.999 | 0.289, duplicate (duplicate, 0.158) | 0.285, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.g422s.heic | 4284x5712 |  | 0.295 | 0.285 | 0.999 | 0.289, duplicate (duplicate, 0.158) | 0.285, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.g444s.heic | 4284x5712 |  | 0.184 | 0.116 | 1.000 | 0.128, duplicate (duplicate, 0.159) | 0.145, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.i420s.heic | 2304x3072 |  | 0.291 | 0.280 | 0.998 | 0.290, duplicate (duplicate, 0.156) | 0.287, duplicate (duplicate, 0.161) |
| cameras/IMG_3044.i420s8-big.heic | 4284x5712 |  | 2.381 | 2.371 | 0.989 | 2.352, similar (duplicate, 0.107) **differs** | 2.353, similar (duplicate, 0.115) **differs** |
| cameras/IMG_3044.i420s8.heic | 2304x3072 |  | 2.378 | 2.358 | 0.989 | 2.354, similar (duplicate, 0.108) **differs** | 2.355, similar (duplicate, 0.124) **differs** |
| cameras/IMG_3044.i422s.heic | 2304x3072 |  | 0.291 | 0.277 | 0.999 | 0.286, duplicate (duplicate, 0.162) | 0.285, duplicate (duplicate, 0.168) |
| cameras/IMG_3044.i444s.heic | 2304x3072 |  | 0.182 | 0.111 | 1.001 | 0.138, duplicate (duplicate, 0.150) | 0.158, duplicate (duplicate, 0.159) |
| cameras/IMG_3044.w420s8.heic | 4284x5712 |  | 0.021 | 0.050 | 1.000 | 0.101, duplicate (duplicate, 0.110) | 0.118, duplicate (duplicate, 0.115) |
| cameras/IMG_3044.w422s-t.heic | 4284x5712 |  | 0.291 | 0.287 | 0.999 | 0.289, duplicate (duplicate, 0.158) | 0.286, duplicate (duplicate, 0.168) |
| cameras/IMG_3049.g420hlg-t.heic | 4284x5712 |  | 1.981 | 1.880 | 0.295 | 1.901, similar (similar, 2.554) | 1.894, similar (similar, 2.542) |
| cameras/IMG_3049.g420s.heic | 4284x5712 |  | 0.282 | 0.280 | 0.996 | 0.288, duplicate (duplicate, 0.208) | 0.281, duplicate (duplicate, 0.234) |
| cameras/IMG_3049.g420s8.heic | 4284x5712 |  | 0.021 | 0.046 | 1.000 | 0.149, duplicate (duplicate, 0.135) | 0.163, duplicate (duplicate, 0.165) |
| cameras/IMG_3049.g422hlg-t.heic | 4284x5712 |  | 1.969 | 1.865 | 0.293 | 1.884, similar (similar, 2.554) | 1.877, similar (similar, 2.542) |
| cameras/IMG_3049.g422pq-t.heic | 4284x5712 |  | 4.360 | 1.904 | 3.576 | 1.291, similar (not matched, 3.728) **differs** | 1.299, similar (not matched, 3.723) **differs** |
| cameras/IMG_3049.g422s-t.heic | 4284x5712 |  | 0.286 | 0.280 | 0.997 | 0.285, duplicate (duplicate, 0.207) | 0.280, duplicate (duplicate, 0.233) |
| cameras/IMG_3049.g422s.heic | 4284x5712 |  | 0.286 | 0.280 | 0.997 | 0.285, duplicate (duplicate, 0.207) | 0.280, duplicate (duplicate, 0.233) |
| cameras/IMG_3049.g444s.heic | 4284x5712 |  | 0.190 | 0.076 | 0.998 | 0.145, duplicate (duplicate, 0.212) | 0.146, duplicate (duplicate, 0.239) |
| cameras/IMG_3049.i420s.heic | 2304x3072 |  | 0.279 | 0.272 | 0.996 | 0.280, duplicate (duplicate, 0.208) | 0.274, duplicate (duplicate, 0.230) |
| cameras/IMG_3049.i420s8.heic | 2304x3072 |  | 4.567 | 4.573 | 0.906 | 4.601, similar (duplicate, 0.129) **differs** | 4.585, similar (duplicate, 0.156) **differs** |
| cameras/IMG_3049.i422s.heic | 2304x3072 |  | 0.284 | 0.277 | 0.998 | 0.275, duplicate (duplicate, 0.219) | 0.268, duplicate (duplicate, 0.239) |
| cameras/IMG_3049.i444s.heic | 2304x3072 |  | 0.209 | 0.075 | 0.998 | 0.137, duplicate (duplicate, 0.213) | 0.141, duplicate (duplicate, 0.239) |
| cameras/IMG_3137.g420hlg-t.heic | 4284x5712 |  | 2.943 | 1.859 | 0.273 | 1.891, similar (similar, 1.962) | 1.883, similar (similar, 1.967) |
| cameras/IMG_3137.g420s.heic | 4284x5712 |  | 0.291 | 0.277 | 0.999 | 0.288, duplicate (duplicate, 0.142) | 0.287, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g420s8.heic | 4284x5712 |  | 0.013 | 0.036 | 1.000 | 0.148, duplicate (duplicate, 0.152) | 0.154, duplicate (duplicate, 0.160) |
| cameras/IMG_3137.g422hlg-t.heic | 4284x5712 |  | 2.945 | 1.858 | 0.273 | 1.895, similar (similar, 1.962) | 1.888, similar (similar, 1.966) |
| cameras/IMG_3137.g422pq-t.heic | 4284x5712 |  | 6.444 | 1.951 | 3.125 | 1.737, similar (not matched, 6.625) **differs** | 1.740, similar (not matched, 6.624) **differs** |
| cameras/IMG_3137.g422s-t.heic | 4284x5712 |  | 0.291 | 0.276 | 1.000 | 0.287, duplicate (duplicate, 0.142) | 0.287, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g422s.heic | 4284x5712 |  | 0.291 | 0.276 | 1.000 | 0.287, duplicate (duplicate, 0.142) | 0.287, duplicate (duplicate, 0.137) |
| cameras/IMG_3137.g444s.heic | 4284x5712 |  | 0.145 | 0.085 | 1.002 | 0.101, duplicate (duplicate, 0.142) | 0.111, duplicate (duplicate, 0.138) |
| cameras/IMG_3137.i420s.heic | 2304x3072 |  | 0.289 | 0.276 | 1.000 | 0.285, duplicate (duplicate, 0.143) | 0.286, duplicate (duplicate, 0.134) |
| cameras/IMG_3137.i420s8.heic | 2304x3072 |  | 0.721 | 0.727 | 1.007 | 0.759, similar (duplicate, 0.143) **differs** | 0.761, similar (duplicate, 0.154) **differs** |
| cameras/IMG_3137.i422s.heic | 2304x3072 |  | 0.285 | 0.274 | 0.998 | 0.285, duplicate (duplicate, 0.145) | 0.285, duplicate (duplicate, 0.136) |
| cameras/IMG_3137.i444s.heic | 2304x3072 |  | 0.149 | 0.094 | 1.002 | 0.119, duplicate (duplicate, 0.142) | 0.129, duplicate (duplicate, 0.133) |
| samples/cts-heifimage_10bit.heic | 4096x3072 | v4.0, intent 0, para 3 g=2.4000 a=0.9479 b=0.0521 c=0.0774 d=0.0405, to sRGB [1.225 -0.225 0.000 -0.042 1.042 0.000 -0.020 -0.079 1.098]; outside sRGB 25.56 % | 0.291 | 0.276 | 0.995 |  |  |
| samples/cts-heifwriter_input.heic | 1920x1080 |  | 0.382 | 12.914 | 0.735 |  |  |
| samples/mpeg-C002.heic | 1280x720 |  | 0.522 | 0.226 | 0.992 |  |  |
| samples/mpeg-C005.heic | 128x72 |  | 0.605 | 1.052 | 0.993 |  |  |
| samples/mpeg-C006.heic | 1280x720 |  | 0.522 | 44.664 | 0.992 |  |  |
| samples/mpeg-C007.heic | 2560x1440 |  | 0.249 | 0.459 | 0.734 |  |  |
| samples/mpeg-C008.heic | 720x1280 |  | 0.532 | 70.745 | 0.991 |  |  |
| samples/mpeg-C013.heic | 300x300 |  | 0.597 | 0.255 | 0.993 |  |  |
| samples/mpeg-C014.heic | 300x300 |  | 0.601 | 80.312 | 0.992 |  |  |
| samples/mpeg-C016.heic | 1280x720 |  | 0.522 | 0.226 | 0.992 |  |  |
| samples/mpeg-C022.heic | 1440x960 |  | 0.268 | 0.444 | 0.734 |  |  |
| samples/mpeg-C023.heic | 1280x720 |  | 0.491 | 0.232 | 0.991 |  |  |
| samples/mpeg-C024.heic | 1280x720 |  | 0.522 | 0.226 | 0.992 |  |  |
| samples/samsung_hdr.heic | 3000x4000 | Media Foundation; v4.3, intent 0, para 3 g=2.4000 a=0.9479 b=0.0521 c=0.0774 d=0.0405, to sRGB [1.225 -0.225 0.000 -0.042 1.042 -0.000 -0.020 -0.079 1.099]; outside sRGB 4.46 % | 0.018 | 0.046 | 1.000 |  |  |
