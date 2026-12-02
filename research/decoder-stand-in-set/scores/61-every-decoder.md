# The stand-in set scored

179 pictures; decoders: android-emulator, imageio, imageio-swift, ios-simulator, magick, wic, wicc.

- android-emulator: 179 measured, 0 could not be decoded
- imageio: 179 measured, 0 could not be decoded
- imageio-swift: 179 measured, 0 could not be decoded
- ios-simulator: 179 measured, 0 could not be decoded
- magick: 179 measured, 0 could not be decoded
- wic: 179 measured, 0 could not be decoded
- wicc: 179 measured, 0 could not be decoded

## android-emulator

1. Verdicts unlike corrected WIC's: 15 of 15931 pairs.
   - iphone-jpeg/IMG_3044.JPEG / made/IMG_3044.stripped.jpg: corrected WIC similar (0.67, 0.58), android-emulator duplicate (0.20, 0.25)
   - iphone-jpeg/IMG_3047.JPEG / originals/IMG_3047.HEIC: corrected WIC similar (2.84, 1.96), android-emulator not matched (3.27, 2.10)
   - iphone-jpeg/IMG_3049.JPEG / made/IMG_3049.stripped.jpg: corrected WIC similar (0.79, 0.58), android-emulator duplicate (0.18, 0.26)
   - made/IMG_3044.recompressed.jpg / made/IMG_3044.stripped.jpg: corrected WIC similar (0.67, 0.59), android-emulator duplicate (0.21, 0.28)
   - made/IMG_3044.resized.jpg / made/IMG_3044.stripped.jpg: corrected WIC similar (0.67, 0.58), android-emulator duplicate (0.18, 0.24)
   - made/IMG_3044.stripped.jpg / originals/IMG_3044.HEIC: corrected WIC similar (0.69, 0.60), android-emulator duplicate (0.21, 0.27)
   - made/IMG_3049.recompressed.jpg / made/IMG_3049.stripped.jpg: corrected WIC similar (0.81, 0.57), android-emulator duplicate (0.24, 0.30)
   - made/IMG_3049.resized.jpg / made/IMG_3049.stripped.jpg: corrected WIC similar (0.80, 0.57), android-emulator duplicate (0.18, 0.26)
   - made/IMG_3049.stripped.jpg / originals/IMG_3049.HEIC: corrected WIC similar (0.82, 0.59), android-emulator duplicate (0.22, 0.29)
   - made/IMG_E3047.recompressed.jpg / made/IMG_E3047.stripped.jpg: corrected WIC similar (0.53, 0.47), android-emulator duplicate (0.25, 0.30)
   - made/IMG_E3047.recompressed.jpg / originals/IMG_3047.HEIC: corrected WIC similar (2.86, 1.97), android-emulator not matched (3.28, 2.09)
   - made/IMG_E3047.resized.jpg / made/IMG_E3047.stripped.jpg: corrected WIC similar (0.54, 0.46), android-emulator duplicate (0.21, 0.28)
   - made/IMG_E3047.resized.jpg / originals/IMG_3047.HEIC: corrected WIC similar (2.86, 1.96), android-emulator not matched (3.29, 2.09)
   - made/IMG_E3047.stripped.jpg / originals/IMG_E3047.HEIC: corrected WIC similar (0.55, 0.47), android-emulator duplicate (0.27, 0.30)
   - originals/IMG_3047.HEIC / originals/IMG_E3047.HEIC: corrected WIC similar (2.84, 1.96), android-emulator not matched (3.28, 2.11)
2. Same-capture pairs over 0.35: 1 of 167; affLuma median 0.121, max 0.399.
   - originals/IMG_E3055.HEIC / iphone-jpeg/IMG_3055.JPEG (edited HEIC and its JPEG): 0.399
   same | edited HEIC and its JPEG: 9 -> 0 duplicate / 9 similar / 0 not matched
   same | HEIC and its JPEG: 50 -> 50 duplicate / 0 similar / 0 not matched
   same | made copy: 108 -> 105 duplicate / 3 similar / 0 not matched
   similar | a moment apart: 8 -> 0 duplicate / 1 similar / 7 not matched
   similar | blurred and sharp: 10 -> 0 duplicate / 0 similar / 10 not matched
   similar | burst neighbours: 13 -> 0 duplicate / 13 similar / 0 not matched
   similar | edited version: 9 -> 0 duplicate / 4 similar / 5 not matched
3. Same file against corrected WIC, HEIC icc (68): affLuma median 0.259, max 0.887; gradNorm median 0.305, max 0.613
3. Same file against corrected WIC, Jpeg (110): affLuma median 0.214, max 0.814; gradNorm median 0.190, max 0.559
3. Same file against corrected WIC, Png (1): affLuma median 0.198, max 0.198; gradNorm median 0.099, max 0.099
4. Sharpness against Magick.NET: 0 of 179 outside 10%; ratio min 0.997, median 1.000, max 1.001.

## imageio

1. Verdicts unlike corrected WIC's: 15 of 15931 pairs.
   - iphone-jpeg/IMG_3044.JPEG / made/IMG_3044.stripped.jpg: corrected WIC similar (0.67, 0.58), imageio duplicate (0.21, 0.26)
   - iphone-jpeg/IMG_3047.JPEG / originals/IMG_3047.HEIC: corrected WIC similar (2.84, 1.96), imageio not matched (3.24, 2.10)
   - iphone-jpeg/IMG_3049.JPEG / made/IMG_3049.stripped.jpg: corrected WIC similar (0.79, 0.58), imageio duplicate (0.23, 0.28)
   - made/IMG_3044.recompressed.jpg / made/IMG_3044.stripped.jpg: corrected WIC similar (0.67, 0.59), imageio duplicate (0.23, 0.29)
   - made/IMG_3044.resized.jpg / made/IMG_3044.stripped.jpg: corrected WIC similar (0.67, 0.58), imageio duplicate (0.20, 0.26)
   - made/IMG_3044.stripped.jpg / originals/IMG_3044.HEIC: corrected WIC similar (0.69, 0.60), imageio duplicate (0.31, 0.38)
   - made/IMG_3049.recompressed.jpg / made/IMG_3049.stripped.jpg: corrected WIC similar (0.81, 0.57), imageio duplicate (0.27, 0.32)
   - made/IMG_3049.resized.jpg / made/IMG_3049.stripped.jpg: corrected WIC similar (0.80, 0.57), imageio duplicate (0.23, 0.26)
   - made/IMG_3049.stripped.jpg / originals/IMG_3049.HEIC: corrected WIC similar (0.82, 0.59), imageio duplicate (0.29, 0.35)
   - made/IMG_E3047.recompressed.jpg / made/IMG_E3047.stripped.jpg: corrected WIC similar (0.53, 0.47), imageio duplicate (0.28, 0.32)
   - made/IMG_E3047.recompressed.jpg / originals/IMG_3047.HEIC: corrected WIC similar (2.86, 1.97), imageio not matched (3.26, 2.10)
   - made/IMG_E3047.resized.jpg / made/IMG_E3047.stripped.jpg: corrected WIC similar (0.54, 0.46), imageio duplicate (0.22, 0.28)
   - made/IMG_E3047.resized.jpg / originals/IMG_3047.HEIC: corrected WIC similar (2.86, 1.96), imageio not matched (3.26, 2.09)
   - made/IMG_E3047.stripped.jpg / originals/IMG_E3047.HEIC: corrected WIC similar (0.55, 0.47), imageio duplicate (0.34, 0.39)
   - originals/IMG_3047.HEIC / originals/IMG_E3047.HEIC: corrected WIC similar (2.84, 1.96), imageio not matched (3.27, 2.10)
2. Same-capture pairs over 0.35: 0 of 167; affLuma median 0.280, max 0.341.
   same | edited HEIC and its JPEG: 9 -> 0 duplicate / 9 similar / 0 not matched
   same | HEIC and its JPEG: 50 -> 50 duplicate / 0 similar / 0 not matched
   same | made copy: 108 -> 105 duplicate / 3 similar / 0 not matched
   similar | a moment apart: 8 -> 0 duplicate / 1 similar / 7 not matched
   similar | blurred and sharp: 10 -> 0 duplicate / 0 similar / 10 not matched
   similar | burst neighbours: 13 -> 0 duplicate / 13 similar / 0 not matched
   similar | edited version: 9 -> 0 duplicate / 4 similar / 5 not matched
3. Same file against corrected WIC, HEIC icc (68): affLuma median 0.261, max 0.850; gradNorm median 0.307, max 0.599
3. Same file against corrected WIC, Jpeg (110): affLuma median 0.315, max 0.874; gradNorm median 0.375, max 0.658
3. Same file against corrected WIC, Png (1): affLuma median 0.202, max 0.202; gradNorm median 0.096, max 0.096
4. Sharpness against Magick.NET: 0 of 179 outside 10%; ratio min 0.989, median 1.000, max 1.011.

## imageio-swift

1. Verdicts unlike corrected WIC's: 15 of 15931 pairs.
   - iphone-jpeg/IMG_3044.JPEG / made/IMG_3044.stripped.jpg: corrected WIC similar (0.67, 0.58), imageio-swift duplicate (0.21, 0.26)
   - iphone-jpeg/IMG_3047.JPEG / originals/IMG_3047.HEIC: corrected WIC similar (2.84, 1.96), imageio-swift not matched (3.24, 2.10)
   - iphone-jpeg/IMG_3049.JPEG / made/IMG_3049.stripped.jpg: corrected WIC similar (0.79, 0.58), imageio-swift duplicate (0.23, 0.28)
   - made/IMG_3044.recompressed.jpg / made/IMG_3044.stripped.jpg: corrected WIC similar (0.67, 0.59), imageio-swift duplicate (0.23, 0.29)
   - made/IMG_3044.resized.jpg / made/IMG_3044.stripped.jpg: corrected WIC similar (0.67, 0.58), imageio-swift duplicate (0.20, 0.26)
   - made/IMG_3044.stripped.jpg / originals/IMG_3044.HEIC: corrected WIC similar (0.69, 0.60), imageio-swift duplicate (0.31, 0.38)
   - made/IMG_3049.recompressed.jpg / made/IMG_3049.stripped.jpg: corrected WIC similar (0.81, 0.57), imageio-swift duplicate (0.27, 0.32)
   - made/IMG_3049.resized.jpg / made/IMG_3049.stripped.jpg: corrected WIC similar (0.80, 0.57), imageio-swift duplicate (0.23, 0.26)
   - made/IMG_3049.stripped.jpg / originals/IMG_3049.HEIC: corrected WIC similar (0.82, 0.59), imageio-swift duplicate (0.29, 0.35)
   - made/IMG_E3047.recompressed.jpg / made/IMG_E3047.stripped.jpg: corrected WIC similar (0.53, 0.47), imageio-swift duplicate (0.28, 0.32)
   - made/IMG_E3047.recompressed.jpg / originals/IMG_3047.HEIC: corrected WIC similar (2.86, 1.97), imageio-swift not matched (3.26, 2.10)
   - made/IMG_E3047.resized.jpg / made/IMG_E3047.stripped.jpg: corrected WIC similar (0.54, 0.46), imageio-swift duplicate (0.22, 0.28)
   - made/IMG_E3047.resized.jpg / originals/IMG_3047.HEIC: corrected WIC similar (2.86, 1.96), imageio-swift not matched (3.26, 2.09)
   - made/IMG_E3047.stripped.jpg / originals/IMG_E3047.HEIC: corrected WIC similar (0.55, 0.47), imageio-swift duplicate (0.34, 0.39)
   - originals/IMG_3047.HEIC / originals/IMG_E3047.HEIC: corrected WIC similar (2.84, 1.96), imageio-swift not matched (3.27, 2.10)
2. Same-capture pairs over 0.35: 0 of 167; affLuma median 0.280, max 0.341.
   same | edited HEIC and its JPEG: 9 -> 0 duplicate / 9 similar / 0 not matched
   same | HEIC and its JPEG: 50 -> 50 duplicate / 0 similar / 0 not matched
   same | made copy: 108 -> 105 duplicate / 3 similar / 0 not matched
   similar | a moment apart: 8 -> 0 duplicate / 1 similar / 7 not matched
   similar | blurred and sharp: 10 -> 0 duplicate / 0 similar / 10 not matched
   similar | burst neighbours: 13 -> 0 duplicate / 13 similar / 0 not matched
   similar | edited version: 9 -> 0 duplicate / 4 similar / 5 not matched
3. Same file against corrected WIC, HEIC icc (68): affLuma median 0.261, max 0.850; gradNorm median 0.307, max 0.599
3. Same file against corrected WIC, Jpeg (110): affLuma median 0.315, max 0.874; gradNorm median 0.375, max 0.658
3. Same file against corrected WIC, Png (1): affLuma median 0.202, max 0.202; gradNorm median 0.096, max 0.096
4. Sharpness against Magick.NET: 0 of 179 outside 10%; ratio min 0.989, median 1.000, max 1.011.

## ios-simulator

1. Verdicts unlike corrected WIC's: 15 of 15931 pairs.
   - iphone-jpeg/IMG_3044.JPEG / made/IMG_3044.stripped.jpg: corrected WIC similar (0.67, 0.58), ios-simulator duplicate (0.19, 0.23)
   - iphone-jpeg/IMG_3047.JPEG / originals/IMG_3047.HEIC: corrected WIC similar (2.84, 1.96), ios-simulator not matched (3.28, 2.09)
   - iphone-jpeg/IMG_3049.JPEG / made/IMG_3049.stripped.jpg: corrected WIC similar (0.79, 0.58), ios-simulator duplicate (0.20, 0.28)
   - made/IMG_3044.recompressed.jpg / made/IMG_3044.stripped.jpg: corrected WIC similar (0.67, 0.59), ios-simulator duplicate (0.21, 0.28)
   - made/IMG_3044.resized.jpg / made/IMG_3044.stripped.jpg: corrected WIC similar (0.67, 0.58), ios-simulator duplicate (0.19, 0.25)
   - made/IMG_3044.stripped.jpg / originals/IMG_3044.HEIC: corrected WIC similar (0.69, 0.60), ios-simulator duplicate (0.21, 0.27)
   - made/IMG_3049.recompressed.jpg / made/IMG_3049.stripped.jpg: corrected WIC similar (0.81, 0.57), ios-simulator duplicate (0.23, 0.29)
   - made/IMG_3049.resized.jpg / made/IMG_3049.stripped.jpg: corrected WIC similar (0.80, 0.57), ios-simulator duplicate (0.19, 0.27)
   - made/IMG_3049.stripped.jpg / originals/IMG_3049.HEIC: corrected WIC similar (0.82, 0.59), ios-simulator duplicate (0.24, 0.30)
   - made/IMG_E3047.recompressed.jpg / made/IMG_E3047.stripped.jpg: corrected WIC similar (0.53, 0.47), ios-simulator duplicate (0.25, 0.31)
   - made/IMG_E3047.recompressed.jpg / originals/IMG_3047.HEIC: corrected WIC similar (2.86, 1.97), ios-simulator not matched (3.30, 2.09)
   - made/IMG_E3047.resized.jpg / made/IMG_E3047.stripped.jpg: corrected WIC similar (0.54, 0.46), ios-simulator duplicate (0.21, 0.29)
   - made/IMG_E3047.resized.jpg / originals/IMG_3047.HEIC: corrected WIC similar (2.86, 1.96), ios-simulator not matched (3.31, 2.08)
   - made/IMG_E3047.stripped.jpg / originals/IMG_E3047.HEIC: corrected WIC similar (0.55, 0.47), ios-simulator duplicate (0.26, 0.30)
   - originals/IMG_3047.HEIC / originals/IMG_E3047.HEIC: corrected WIC similar (2.84, 1.96), ios-simulator not matched (3.28, 2.09)
2. Same-capture pairs over 0.35: 1 of 167; affLuma median 0.117, max 0.374.
   - originals/IMG_E3055.HEIC / iphone-jpeg/IMG_3055.JPEG (edited HEIC and its JPEG): 0.374
   same | edited HEIC and its JPEG: 9 -> 0 duplicate / 9 similar / 0 not matched
   same | HEIC and its JPEG: 50 -> 50 duplicate / 0 similar / 0 not matched
   same | made copy: 108 -> 105 duplicate / 3 similar / 0 not matched
   similar | a moment apart: 8 -> 0 duplicate / 1 similar / 7 not matched
   similar | blurred and sharp: 10 -> 0 duplicate / 0 similar / 10 not matched
   similar | burst neighbours: 13 -> 0 duplicate / 13 similar / 0 not matched
   similar | edited version: 9 -> 0 duplicate / 4 similar / 5 not matched
3. Same file against corrected WIC, HEIC icc (68): affLuma median 0.253, max 0.876; gradNorm median 0.302, max 0.613
3. Same file against corrected WIC, Jpeg (110): affLuma median 0.215, max 0.794; gradNorm median 0.206, max 0.575
3. Same file against corrected WIC, Png (1): affLuma median 0.202, max 0.202; gradNorm median 0.096, max 0.096
4. Sharpness against Magick.NET: 0 of 179 outside 10%; ratio min 0.995, median 1.000, max 1.001.

## magick

1. Verdicts unlike corrected WIC's: 15 of 15931 pairs.
   - iphone-jpeg/IMG_3044.JPEG / made/IMG_3044.stripped.jpg: corrected WIC similar (0.67, 0.58), magick duplicate (0.19, 0.25)
   - iphone-jpeg/IMG_3047.JPEG / originals/IMG_3047.HEIC: corrected WIC similar (2.84, 1.96), magick not matched (3.27, 2.10)
   - iphone-jpeg/IMG_3049.JPEG / made/IMG_3049.stripped.jpg: corrected WIC similar (0.79, 0.58), magick duplicate (0.18, 0.26)
   - made/IMG_3044.recompressed.jpg / made/IMG_3044.stripped.jpg: corrected WIC similar (0.67, 0.59), magick duplicate (0.21, 0.28)
   - made/IMG_3044.resized.jpg / made/IMG_3044.stripped.jpg: corrected WIC similar (0.67, 0.58), magick duplicate (0.18, 0.24)
   - made/IMG_3044.stripped.jpg / originals/IMG_3044.HEIC: corrected WIC similar (0.69, 0.60), magick duplicate (0.19, 0.24)
   - made/IMG_3049.recompressed.jpg / made/IMG_3049.stripped.jpg: corrected WIC similar (0.81, 0.57), magick duplicate (0.24, 0.30)
   - made/IMG_3049.resized.jpg / made/IMG_3049.stripped.jpg: corrected WIC similar (0.80, 0.57), magick duplicate (0.18, 0.26)
   - made/IMG_3049.stripped.jpg / originals/IMG_3049.HEIC: corrected WIC similar (0.82, 0.59), magick duplicate (0.18, 0.26)
   - made/IMG_E3047.recompressed.jpg / made/IMG_E3047.stripped.jpg: corrected WIC similar (0.53, 0.47), magick duplicate (0.25, 0.30)
   - made/IMG_E3047.recompressed.jpg / originals/IMG_3047.HEIC: corrected WIC similar (2.86, 1.97), magick not matched (3.28, 2.10)
   - made/IMG_E3047.resized.jpg / made/IMG_E3047.stripped.jpg: corrected WIC similar (0.54, 0.46), magick duplicate (0.21, 0.28)
   - made/IMG_E3047.resized.jpg / originals/IMG_3047.HEIC: corrected WIC similar (2.86, 1.96), magick not matched (3.29, 2.09)
   - made/IMG_E3047.stripped.jpg / originals/IMG_E3047.HEIC: corrected WIC similar (0.55, 0.47), magick duplicate (0.26, 0.29)
   - originals/IMG_3047.HEIC / originals/IMG_E3047.HEIC: corrected WIC similar (2.84, 1.96), magick not matched (3.27, 2.10)
2. Same-capture pairs over 0.35: 1 of 167; affLuma median 0.111, max 0.392.
   - originals/IMG_E3055.HEIC / iphone-jpeg/IMG_3055.JPEG (edited HEIC and its JPEG): 0.392
   same | edited HEIC and its JPEG: 9 -> 0 duplicate / 9 similar / 0 not matched
   same | HEIC and its JPEG: 50 -> 50 duplicate / 0 similar / 0 not matched
   same | made copy: 108 -> 105 duplicate / 3 similar / 0 not matched
   similar | a moment apart: 8 -> 0 duplicate / 1 similar / 7 not matched
   similar | blurred and sharp: 10 -> 0 duplicate / 0 similar / 10 not matched
   similar | burst neighbours: 13 -> 0 duplicate / 13 similar / 0 not matched
   similar | edited version: 9 -> 0 duplicate / 4 similar / 5 not matched
3. Same file against corrected WIC, HEIC icc (68): affLuma median 0.255, max 0.847; gradNorm median 0.301, max 0.606
3. Same file against corrected WIC, Jpeg (110): affLuma median 0.212, max 0.817; gradNorm median 0.190, max 0.561
3. Same file against corrected WIC, Png (1): affLuma median 0.148, max 0.148; gradNorm median 0.088, max 0.088

## wic

1. Verdicts unlike corrected WIC's: 0 of 15931 pairs.
2. Same-capture pairs over 0.35: 13 of 167; affLuma median 0.207, max 0.824.
   - originals/IMG_3044.HEIC / made/IMG_3044.stripped.jpg (made copy): 0.692
   - iphone-jpeg/IMG_3044.JPEG / made/IMG_3044.stripped.jpg (made copy): 0.673
   - made/IMG_3044.recompressed.jpg / made/IMG_3044.stripped.jpg (made copy): 0.674
   - made/IMG_3044.resized.jpg / made/IMG_3044.stripped.jpg (made copy): 0.674
   - originals/IMG_E3047.HEIC / made/IMG_E3047.stripped.jpg (made copy): 0.569
   - iphone-jpeg/IMG_3047.JPEG / made/IMG_E3047.stripped.jpg (made copy): 0.551
   - made/IMG_E3047.recompressed.jpg / made/IMG_E3047.stripped.jpg (made copy): 0.534
   - made/IMG_E3047.resized.jpg / made/IMG_E3047.stripped.jpg (made copy): 0.538
   - originals/IMG_3049.HEIC / made/IMG_3049.stripped.jpg (made copy): 0.824
   - iphone-jpeg/IMG_3049.JPEG / made/IMG_3049.stripped.jpg (made copy): 0.794
   - made/IMG_3049.recompressed.jpg / made/IMG_3049.stripped.jpg (made copy): 0.807
   - made/IMG_3049.resized.jpg / made/IMG_3049.stripped.jpg (made copy): 0.796
   - originals/IMG_E3057.HEIC / iphone-jpeg/IMG_3057.JPEG (edited HEIC and its JPEG): 0.436
   same | edited HEIC and its JPEG: 9 -> 0 duplicate / 9 similar / 0 not matched
   same | HEIC and its JPEG: 50 -> 50 duplicate / 0 similar / 0 not matched
   same | made copy: 108 -> 94 duplicate / 14 similar / 0 not matched
   similar | a moment apart: 8 -> 0 duplicate / 1 similar / 7 not matched
   similar | blurred and sharp: 10 -> 0 duplicate / 0 similar / 10 not matched
   similar | burst neighbours: 13 -> 0 duplicate / 13 similar / 0 not matched
   similar | edited version: 9 -> 0 duplicate / 5 similar / 4 not matched
3. Same file against corrected WIC, HEIC icc (68): affLuma median 0.221, max 0.238; gradNorm median 0.290, max 0.314
3. Same file against corrected WIC, Jpeg (110): affLuma median 0.000, max 0.000; gradNorm median 0.000, max 0.000
3. Same file against corrected WIC, Png (1): affLuma median 0.000, max 0.000; gradNorm median 0.000, max 0.000
4. Sharpness against Magick.NET: 0 of 179 outside 10%; ratio min 0.923, median 1.003, max 1.008.

## wicc

1. Verdicts unlike corrected WIC's: 0 of 15931 pairs.
2. Same-capture pairs over 0.35: 12 of 167; affLuma median 0.166, max 0.824.
   - originals/IMG_3044.HEIC / made/IMG_3044.stripped.jpg (made copy): 0.690
   - iphone-jpeg/IMG_3044.JPEG / made/IMG_3044.stripped.jpg (made copy): 0.673
   - made/IMG_3044.recompressed.jpg / made/IMG_3044.stripped.jpg (made copy): 0.674
   - made/IMG_3044.resized.jpg / made/IMG_3044.stripped.jpg (made copy): 0.674
   - originals/IMG_E3047.HEIC / made/IMG_E3047.stripped.jpg (made copy): 0.551
   - iphone-jpeg/IMG_3047.JPEG / made/IMG_E3047.stripped.jpg (made copy): 0.551
   - made/IMG_E3047.recompressed.jpg / made/IMG_E3047.stripped.jpg (made copy): 0.534
   - made/IMG_E3047.resized.jpg / made/IMG_E3047.stripped.jpg (made copy): 0.538
   - originals/IMG_3049.HEIC / made/IMG_3049.stripped.jpg (made copy): 0.824
   - iphone-jpeg/IMG_3049.JPEG / made/IMG_3049.stripped.jpg (made copy): 0.794
   - made/IMG_3049.recompressed.jpg / made/IMG_3049.stripped.jpg (made copy): 0.807
   - made/IMG_3049.resized.jpg / made/IMG_3049.stripped.jpg (made copy): 0.796
   same | edited HEIC and its JPEG: 9 -> 0 duplicate / 9 similar / 0 not matched
   same | HEIC and its JPEG: 50 -> 50 duplicate / 0 similar / 0 not matched
   same | made copy: 108 -> 94 duplicate / 14 similar / 0 not matched
   similar | a moment apart: 8 -> 0 duplicate / 1 similar / 7 not matched
   similar | blurred and sharp: 10 -> 0 duplicate / 0 similar / 10 not matched
   similar | burst neighbours: 13 -> 0 duplicate / 13 similar / 0 not matched
   similar | edited version: 9 -> 0 duplicate / 5 similar / 4 not matched
4. Sharpness against Magick.NET: 0 of 179 outside 10%; ratio min 0.922, median 1.003, max 1.009.

## Blurry below 170

- android-emulator: IMG_3124.JPEG, IMG_3126.JPEG, IMG_3124.HEIC, IMG_3126.HEIC
- imageio: IMG_3124.JPEG, IMG_3126.JPEG, IMG_3124.HEIC, IMG_3126.HEIC
- imageio-swift: IMG_3124.JPEG, IMG_3126.JPEG, IMG_3124.HEIC, IMG_3126.HEIC
- ios-simulator: IMG_3124.JPEG, IMG_3126.JPEG, IMG_3124.HEIC, IMG_3126.HEIC
- magick: IMG_3124.JPEG, IMG_3126.JPEG, IMG_3124.HEIC, IMG_3126.HEIC
- wic: IMG_3124.JPEG, IMG_3126.JPEG, IMG_3124.HEIC, IMG_3126.HEIC
- wicc: IMG_3124.JPEG, IMG_3126.JPEG, IMG_3124.HEIC, IMG_3126.HEIC

## The same file through two decoders (affLuma: median / 90th percentile / max)

- android-emulator / imageio: 0.286 / 0.297 / 0.308 (IMG_E3055.HEIC)
- android-emulator / imageio-swift: 0.286 / 0.297 / 0.308 (IMG_E3055.HEIC)
- android-emulator / ios-simulator: 0.064 / 0.088 / 0.189 (IMG_3055.JPEG)
- android-emulator / magick: 0.013 / 0.056 / 0.177 (IMG_E3055.HEIC)
- android-emulator / wic: 0.224 / 0.345 / 0.881 (IMG_3049.HEIC)
- android-emulator / wicc: 0.229 / 0.340 / 0.887 (IMG_3049.HEIC)
- imageio / imageio-swift: 0.000 / 0.000 / 0.000 (IMG_E3057.HEIC)
- imageio / ios-simulator: 0.285 / 0.296 / 0.309 (IMG_3074.JPEG)
- imageio / magick: 0.286 / 0.297 / 0.309 (IMG_3055.JPEG)
- imageio / wic: 0.301 / 0.373 / 0.874 (IMG_3049.recompressed.jpg)
- imageio / wicc: 0.299 / 0.362 / 0.874 (IMG_3049.recompressed.jpg)
- imageio-swift / ios-simulator: 0.285 / 0.296 / 0.309 (IMG_3074.JPEG)
- imageio-swift / magick: 0.286 / 0.297 / 0.309 (IMG_3055.JPEG)
- imageio-swift / wic: 0.301 / 0.373 / 0.874 (IMG_3049.recompressed.jpg)
- imageio-swift / wicc: 0.299 / 0.362 / 0.874 (IMG_3049.recompressed.jpg)
- ios-simulator / magick: 0.055 / 0.086 / 0.190 (IMG_3055.JPEG)
- ios-simulator / wic: 0.224 / 0.342 / 0.874 (IMG_3049.HEIC)
- ios-simulator / wicc: 0.228 / 0.340 / 0.876 (IMG_3049.HEIC)
- magick / wic: 0.224 / 0.346 / 0.847 (IMG_3049.HEIC)
- magick / wicc: 0.227 / 0.344 / 0.847 (IMG_3049.HEIC)
- wic / wicc: 0.000 / 0.226 / 0.238 (IMG_3140.HEIC)
