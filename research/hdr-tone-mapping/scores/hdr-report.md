# Issue #92: HDR photos tone-mapped

1254 HDR files or renderings; routes: imageio, magick, wic.

Each row: an HDR copy (PQ or HLG) of each stand-in photo with a gain map, read one way. Columns: how many read; same-capture pairs over 0.40 (against the original and against the iPhone JPEG); duplicates found of the original and of the JPEG; the median and largest affLuma to the original and to the JPEG; how many verdicts against every other picture differ from Magick.NET's verdict on the original; sharpness against the original, median and the furthest off.

| Route | Read | Over 0.40 | Original: duplicate / similar / not matched | Duplicate of JPEG | affLuma to original (median, max) | affLuma to JPEG (median, max) | Verdicts unlike the original's | Sharpness / original |
|---|---|---|---|---|---|---|---|---|
| imageio: hdr hlg | 57/57 | 114 | 5 / 52 / 0 | 3/57 | 1.120, 4.049 | 1.271, 11.858 | 1 of 8037 | 0.793, 0.629 |
| imageio: hdr pq | 57/57 | 114 | 5 / 52 / 0 | 3/57 | 1.112, 4.072 | 1.280, 11.874 | 1 of 8037 | 0.791, 0.625 |
| as decoded hlg | 57/57 | 114 | 0 / 47 / 10 | 0/57 | 2.272, 9.650 | 2.274, 15.011 | 7 of 8037 | 0.722, 0.360 |
| as decoded pq | 57/57 | 114 | 0 / 10 / 47 | 0/57 | 3.819, 11.157 | 3.796, 13.915 | 7 of 8037 | 0.292, 0.189 |
| tm-bt2390 hlg | 57/57 | 114 | 0 / 47 / 10 | 0/57 | 2.063, 7.924 | 2.080, 15.285 | 7 of 8037 | 1.086, 1.623 |
| tm-bt2390 hlgs | 57/57 | 114 | 0 / 28 / 29 | 0/57 | 3.215, 10.936 | 3.214, 15.719 | 7 of 8037 | 0.938, 0.510 |
| tm-bt2390 pq | 57/57 | 114 | 0 / 47 / 10 | 0/57 | 2.068, 7.924 | 2.095, 15.305 | 7 of 8037 | 1.096, 1.627 |
| tm-bt2446a hlg | 57/57 | 114 | 1 / 56 / 0 | 0/57 | 1.170, 5.709 | 1.303, 12.220 | 2 of 8037 | 0.627, 0.447 |
| tm-bt2446a hlgs | 57/57 | 114 | 0 / 57 / 0 | 0/57 | 1.728, 6.954 | 1.783, 12.541 | 3 of 8037 | 0.528, 0.338 |
| tm-bt2446a pq | 57/57 | 114 | 1 / 56 / 0 | 0/57 | 1.178, 5.750 | 1.304, 12.234 | 2 of 8037 | 0.628, 0.447 |
| tm-clip hlg | 57/57 | 114 | 0 / 48 / 9 | 0/57 | 2.256, 6.760 | 2.518, 14.379 | 1 of 8037 | 1.294, 1.739 |
| tm-clip hlgs | 57/57 | 114 | 0 / 46 / 11 | 0/57 | 2.242, 7.584 | 2.304, 15.098 | 5 of 8037 | 1.125, 1.507 |
| tm-clip pq | 57/57 | 114 | 0 / 48 / 9 | 0/57 | 2.266, 6.744 | 2.531, 14.396 | 1 of 8037 | 1.298, 1.742 |
| tm-clip8 hlg | 57/57 | 114 | 0 / 48 / 9 | 0/57 | 2.259, 6.759 | 2.514, 14.374 | 1 of 8037 | 1.295, 1.739 |
| tm-clip8 hlgs | 57/57 | 114 | 0 / 46 / 11 | 0/57 | 2.241, 7.587 | 2.302, 15.102 | 5 of 8037 | 1.125, 1.505 |
| tm-clip8 pq | 57/57 | 114 | 0 / 48 / 9 | 0/57 | 2.273, 6.744 | 2.533, 14.399 | 1 of 8037 | 1.300, 1.743 |
| tm-hlgsdr hlg | 57/57 | 114 | 0 / 50 / 7 | 0/57 | 2.285, 7.998 | 2.285, 14.430 | 7 of 8037 | 0.773, 0.407 |
| tm-hlgsdr hlgs | 57/57 | 114 | 0 / 50 / 7 | 0/57 | 2.285, 7.998 | 2.285, 14.430 | 7 of 8037 | 0.773, 0.407 |
| tm-knee hlg | 57/57 | 114 | 0 / 43 / 14 | 0/57 | 2.133, 7.927 | 2.141, 15.250 | 7 of 8037 | 1.186, 1.727 |
| tm-knee hlgs | 57/57 | 114 | 0 / 29 / 28 | 0/57 | 3.021, 10.777 | 3.018, 16.311 | 7 of 8037 | 1.024, 1.494 |
| tm-knee pq | 57/57 | 114 | 0 / 43 / 14 | 0/57 | 2.152, 7.915 | 2.158, 15.270 | 7 of 8037 | 1.190, 1.730 |
| tm-reinhard hlg | 57/57 | 114 | 0 / 46 / 11 | 0/57 | 2.461, 7.888 | 2.502, 13.293 | 7 of 8037 | 0.697, 0.392 |
| tm-reinhard hlgs | 57/57 | 114 | 0 / 18 / 39 | 0/57 | 3.871, 9.993 | 3.917, 13.359 | 7 of 8037 | 0.596, 0.349 |
| tm-reinhard pq | 57/57 | 114 | 0 / 45 / 12 | 0/57 | 2.430, 7.886 | 2.461, 13.313 | 7 of 8037 | 0.702, 0.391 |
| wic: hdr hlg | 57/57 | 114 | 0 / 40 / 17 | 0/57 | 2.620, 9.602 | 2.673, 11.471 | 2 of 8037 | 0.349, 0.264 |
| wic: hdr pq | 57/57 | 114 | 0 / 44 / 13 | 0/57 | 2.777, 6.619 | 2.880, 13.134 | 4 of 8037 | 1.056, 1.579 |

## PQ and HLG copies of one capture, through one route

| Route | Pairs | affLuma (median, max) | Duplicates |
|---|---|---|---|
| imageio: hdr, pq / hlg | 57 | 0.085, 0.171 | 57 |
| hdr, pq / hlg | 57 | 2.106, 4.318 | 0 |
| tm-bt2390, pq / hlg | 57 | 0.126, 0.207 | 56 |
| tm-bt2390, pq / hlgs | 57 | 2.012, 4.009 | 0 |
| tm-bt2446a, pq / hlg | 57 | 0.095, 0.153 | 57 |
| tm-bt2446a, pq / hlgs | 57 | 1.116, 1.890 | 0 |
| tm-clip, pq / hlg | 57 | 0.118, 0.186 | 57 |
| tm-clip, pq / hlgs | 57 | 1.762, 3.236 | 0 |
| tm-clip8, pq / hlg | 57 | 0.129, 0.220 | 55 |
| tm-clip8, pq / hlgs | 57 | 1.757, 3.230 | 0 |
| tm-knee, pq / hlg | 57 | 0.129, 0.212 | 55 |
| tm-knee, pq / hlgs | 57 | 2.010, 4.128 | 0 |
| tm-reinhard, pq / hlg | 57 | 0.118, 0.205 | 56 |
| tm-reinhard, pq / hlgs | 57 | 1.412, 2.535 | 0 |
| wic: hdr, pq / hlg | 57 | 3.815, 11.438 | 0 |

## Each curve against each system's own rendering of the same file

affLuma, median and max, between the curve's picture (through Magick.NET) and the system's reading of the HDR file.

| Curve | imageio | wic |
|---|---|---|
| bt2390 hlg | 3.004, 7.065 | 4.645, 13.094 |
| bt2390 hlgs | 3.998, 8.557 | 5.309, 13.769 |
| bt2390 pq | 2.991, 7.003 | 3.171, 5.489 |
| bt2446a hlg | 1.003, 2.176 | 2.145, 5.432 |
| bt2446a hlgs | 1.784, 3.714 | 2.724, 6.388 |
| bt2446a pq | 0.986, 2.174 | 2.644, 6.540 |
| clip hlg | 1.738, 6.283 | 3.926, 12.903 |
| clip hlgs | 2.745, 7.438 | 4.452, 13.483 |
| clip pq | 1.724, 6.234 | 1.650, 3.318 |
| clip8 hlg | 1.730, 6.281 | 3.926, 12.900 |
| clip8 hlgs | 2.741, 7.436 | 4.452, 13.482 |
| clip8 pq | 1.720, 6.231 | 1.648, 3.321 |
| hlgsdr hlg | 2.642, 5.233 | 4.259, 10.155 |
| hlgsdr hlgs | 2.642, 5.233 | 4.259, 10.155 |
| knee hlg | 3.095, 7.886 | 5.002, 13.986 |
| knee hlgs | 4.301, 9.353 | 5.459, 14.733 |
| knee pq | 3.073, 7.821 | 2.284, 5.144 |
| reinhard hlg | 3.008, 5.635 | 4.156, 9.922 |
| reinhard hlgs | 4.245, 7.824 | 4.585, 10.493 |
| reinhard pq | 2.982, 5.609 | 4.185, 6.409 |

## Details

- imageio: hdr hlg: IMG_3054.hlg / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (6.46, 2.17)
- imageio: hdr pq: IMG_3054.pq / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (6.47, 2.14)
- as decoded hlg: IMG_3051.hlg / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (3.60, 2.24)
- as decoded hlg: IMG_3054.hlg / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (8.96, 2.04)
- as decoded hlg: IMG_3055.hlg / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (9.32, 2.73)
- as decoded hlg: IMG_3070.hlg / iphone-jpeg/IMG_3071.JPEG: original similar (1.32, 1.65), this not matched (2.71, 2.07)
- as decoded hlg: IMG_3070.hlg / originals/IMG_3071.HEIC: original similar (1.33, 1.65), this not matched (2.71, 2.08)
- as decoded hlg: IMG_3071.hlg / iphone-jpeg/IMG_3070.JPEG: original similar (1.33, 1.66), this not matched (2.78, 2.15)
- as decoded hlg: IMG_3071.hlg / originals/IMG_3070.HEIC: original similar (1.33, 1.65), this not matched (2.78, 2.14)
- as decoded pq: IMG_3051.pq / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (6.26, 3.68)
- as decoded pq: IMG_3054.pq / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (11.92, 3.41)
- as decoded pq: IMG_3055.pq / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (9.80, 3.19)
- as decoded pq: IMG_3070.pq / iphone-jpeg/IMG_3071.JPEG: original similar (1.32, 1.65), this not matched (4.07, 2.50)
- as decoded pq: IMG_3070.pq / originals/IMG_3071.HEIC: original similar (1.33, 1.65), this not matched (4.07, 2.51)
- as decoded pq: IMG_3071.pq / iphone-jpeg/IMG_3070.JPEG: original similar (1.33, 1.66), this not matched (4.16, 2.64)
- as decoded pq: IMG_3071.pq / originals/IMG_3070.HEIC: original similar (1.33, 1.65), this not matched (4.16, 2.64)
- tm-bt2390 hlg: IMG_3051.hlg / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (3.87, 2.56)
- tm-bt2390 hlg: IMG_3054.hlg / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (8.29, 2.16)
- tm-bt2390 hlg: IMG_3055.hlg / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (8.94, 2.64)
- tm-bt2390 hlg: IMG_3070.hlg / iphone-jpeg/IMG_3071.JPEG: original similar (1.32, 1.65), this not matched (2.28, 2.02)
- tm-bt2390 hlg: IMG_3070.hlg / originals/IMG_3071.HEIC: original similar (1.33, 1.65), this not matched (2.29, 2.02)
- tm-bt2390 hlg: IMG_3071.hlg / iphone-jpeg/IMG_3070.JPEG: original similar (1.33, 1.66), this not matched (2.45, 2.09)
- tm-bt2390 hlg: IMG_3071.hlg / originals/IMG_3070.HEIC: original similar (1.33, 1.65), this not matched (2.45, 2.09)
- tm-bt2390 hlgs: IMG_3051.hlgs / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (5.42, 3.52)
- tm-bt2390 hlgs: IMG_3054.hlgs / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (10.48, 2.92)
- tm-bt2390 hlgs: IMG_3055.hlgs / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (10.15, 3.10)
- tm-bt2390 hlgs: IMG_3070.hlgs / iphone-jpeg/IMG_3071.JPEG: original similar (1.32, 1.65), this not matched (3.46, 2.47)
- tm-bt2390 hlgs: IMG_3070.hlgs / originals/IMG_3071.HEIC: original similar (1.33, 1.65), this not matched (3.48, 2.48)
- tm-bt2390 hlgs: IMG_3071.hlgs / iphone-jpeg/IMG_3070.JPEG: original similar (1.33, 1.66), this not matched (3.44, 2.57)
- tm-bt2390 hlgs: IMG_3071.hlgs / originals/IMG_3070.HEIC: original similar (1.33, 1.65), this not matched (3.44, 2.57)
- tm-bt2390 pq: IMG_3051.pq / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (3.84, 2.55)
- tm-bt2390 pq: IMG_3054.pq / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (8.32, 2.15)
- tm-bt2390 pq: IMG_3055.pq / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (8.99, 2.63)
- tm-bt2390 pq: IMG_3070.pq / iphone-jpeg/IMG_3071.JPEG: original similar (1.32, 1.65), this not matched (2.30, 2.02)
- tm-bt2390 pq: IMG_3070.pq / originals/IMG_3071.HEIC: original similar (1.33, 1.65), this not matched (2.31, 2.02)
- tm-bt2390 pq: IMG_3071.pq / iphone-jpeg/IMG_3070.JPEG: original similar (1.33, 1.66), this not matched (2.47, 2.09)
- tm-bt2390 pq: IMG_3071.pq / originals/IMG_3070.HEIC: original similar (1.33, 1.65), this not matched (2.47, 2.09)
- tm-bt2446a hlg: IMG_3050.hlg / originals/IMG_E3050.HEIC: original not matched (2.38, 2.07), this similar (2.02, 1.71)
- tm-bt2446a hlg: IMG_3054.hlg / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (6.87, 2.09)
- tm-bt2446a hlgs: IMG_3050.hlgs / originals/IMG_E3050.HEIC: original not matched (2.38, 2.07), this similar (2.16, 1.52)
- tm-bt2446a hlgs: IMG_3054.hlgs / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (7.87, 2.36)
- tm-bt2446a hlgs: IMG_3055.hlgs / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (6.17, 2.06)
- tm-bt2446a pq: IMG_3050.pq / originals/IMG_E3050.HEIC: original not matched (2.38, 2.07), this similar (2.03, 1.70)
- tm-bt2446a pq: IMG_3054.pq / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (6.88, 2.08)
- tm-clip hlg: IMG_3051.hlg / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (3.26, 2.59)
- tm-clip hlgs: IMG_3051.hlgs / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (3.91, 3.02)
- tm-clip hlgs: IMG_3054.hlgs / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (7.91, 2.33)
- tm-clip hlgs: IMG_3055.hlgs / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (6.61, 2.31)
- tm-clip hlgs: IMG_3071.hlgs / iphone-jpeg/IMG_3070.JPEG: original similar (1.33, 1.66), this not matched (2.44, 2.03)
- tm-clip hlgs: IMG_3071.hlgs / originals/IMG_3070.HEIC: original similar (1.33, 1.65), this not matched (2.44, 2.03)
- tm-clip pq: IMG_3051.pq / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (3.25, 2.60)
- tm-clip8 hlg: IMG_3051.hlg / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (3.26, 2.60)
- tm-clip8 hlgs: IMG_3051.hlgs / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (3.91, 3.02)
- tm-clip8 hlgs: IMG_3054.hlgs / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (7.91, 2.33)
- tm-clip8 hlgs: IMG_3055.hlgs / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (6.61, 2.32)
- tm-clip8 hlgs: IMG_3071.hlgs / iphone-jpeg/IMG_3070.JPEG: original similar (1.33, 1.66), this not matched (2.45, 2.04)
- tm-clip8 hlgs: IMG_3071.hlgs / originals/IMG_3070.HEIC: original similar (1.33, 1.65), this not matched (2.44, 2.03)
- tm-clip8 pq: IMG_3051.pq / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (3.25, 2.59)
- tm-hlgsdr hlg: IMG_3051.hlg / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (3.62, 2.22)
- tm-hlgsdr hlg: IMG_3054.hlg / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (6.99, 2.03)
- tm-hlgsdr hlg: IMG_3055.hlg / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (8.21, 2.56)
- tm-hlgsdr hlg: IMG_3070.hlg / iphone-jpeg/IMG_3071.JPEG: original similar (1.32, 1.65), this not matched (2.81, 2.06)
- tm-hlgsdr hlg: IMG_3070.hlg / originals/IMG_3071.HEIC: original similar (1.33, 1.65), this not matched (2.81, 2.07)
- tm-hlgsdr hlg: IMG_3071.hlg / iphone-jpeg/IMG_3070.JPEG: original similar (1.33, 1.66), this not matched (2.79, 2.08)
- tm-hlgsdr hlg: IMG_3071.hlg / originals/IMG_3070.HEIC: original similar (1.33, 1.65), this not matched (2.79, 2.07)
- tm-hlgsdr hlgs: IMG_3051.hlgs / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (3.62, 2.22)
- tm-hlgsdr hlgs: IMG_3054.hlgs / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (6.99, 2.03)
- tm-hlgsdr hlgs: IMG_3055.hlgs / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (8.21, 2.56)
- tm-hlgsdr hlgs: IMG_3070.hlgs / iphone-jpeg/IMG_3071.JPEG: original similar (1.32, 1.65), this not matched (2.81, 2.06)
- tm-hlgsdr hlgs: IMG_3070.hlgs / originals/IMG_3071.HEIC: original similar (1.33, 1.65), this not matched (2.81, 2.07)
- tm-hlgsdr hlgs: IMG_3071.hlgs / iphone-jpeg/IMG_3070.JPEG: original similar (1.33, 1.66), this not matched (2.79, 2.08)
- tm-hlgsdr hlgs: IMG_3071.hlgs / originals/IMG_3070.HEIC: original similar (1.33, 1.65), this not matched (2.79, 2.07)
- tm-knee hlg: IMG_3051.hlg / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (3.87, 2.83)
- tm-knee hlg: IMG_3054.hlg / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (7.32, 2.05)
- tm-knee hlg: IMG_3055.hlg / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (9.70, 2.97)
- tm-knee hlg: IMG_3070.hlg / iphone-jpeg/IMG_3071.JPEG: original similar (1.32, 1.65), this not matched (2.49, 2.07)
- tm-knee hlg: IMG_3070.hlg / originals/IMG_3071.HEIC: original similar (1.33, 1.65), this not matched (2.48, 2.07)
- tm-knee hlg: IMG_3071.hlg / iphone-jpeg/IMG_3070.JPEG: original similar (1.33, 1.66), this not matched (2.71, 2.13)
- tm-knee hlg: IMG_3071.hlg / originals/IMG_3070.HEIC: original similar (1.33, 1.65), this not matched (2.71, 2.12)
- tm-knee hlgs: IMG_3051.hlgs / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (5.21, 3.60)
- tm-knee hlgs: IMG_3054.hlgs / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (9.74, 2.74)
- tm-knee hlgs: IMG_3055.hlgs / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (11.73, 3.42)
- tm-knee hlgs: IMG_3070.hlgs / iphone-jpeg/IMG_3071.JPEG: original similar (1.32, 1.65), this not matched (2.66, 2.23)
- tm-knee hlgs: IMG_3070.hlgs / originals/IMG_3071.HEIC: original similar (1.33, 1.65), this not matched (2.66, 2.24)
- tm-knee hlgs: IMG_3071.hlgs / iphone-jpeg/IMG_3070.JPEG: original similar (1.33, 1.66), this not matched (2.85, 2.36)
- tm-knee hlgs: IMG_3071.hlgs / originals/IMG_3070.HEIC: original similar (1.33, 1.65), this not matched (2.85, 2.35)
- tm-knee pq: IMG_3051.pq / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (3.87, 2.83)
- tm-knee pq: IMG_3054.pq / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (7.34, 2.05)
- tm-knee pq: IMG_3055.pq / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (9.75, 2.96)
- tm-knee pq: IMG_3070.pq / iphone-jpeg/IMG_3071.JPEG: original similar (1.32, 1.65), this not matched (2.50, 2.07)
- tm-knee pq: IMG_3070.pq / originals/IMG_3071.HEIC: original similar (1.33, 1.65), this not matched (2.49, 2.07)
- tm-knee pq: IMG_3071.pq / iphone-jpeg/IMG_3070.JPEG: original similar (1.33, 1.66), this not matched (2.72, 2.12)
- tm-knee pq: IMG_3071.pq / originals/IMG_3070.HEIC: original similar (1.33, 1.65), this not matched (2.71, 2.12)
- tm-reinhard hlg: IMG_3051.hlg / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (3.83, 2.37)
- tm-reinhard hlg: IMG_3054.hlg / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (8.75, 2.56)
- tm-reinhard hlg: IMG_3055.hlg / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (6.89, 2.38)
- tm-reinhard hlg: IMG_3070.hlg / iphone-jpeg/IMG_3071.JPEG: original similar (1.32, 1.65), this not matched (3.22, 2.13)
- tm-reinhard hlg: IMG_3070.hlg / originals/IMG_3071.HEIC: original similar (1.33, 1.65), this not matched (3.23, 2.14)
- tm-reinhard hlg: IMG_3071.hlg / iphone-jpeg/IMG_3070.JPEG: original similar (1.33, 1.66), this not matched (3.22, 2.21)
- tm-reinhard hlg: IMG_3071.hlg / originals/IMG_3070.HEIC: original similar (1.33, 1.65), this not matched (3.22, 2.20)
- tm-reinhard hlgs: IMG_3051.hlgs / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (5.68, 3.43)
- tm-reinhard hlgs: IMG_3054.hlgs / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (9.99, 3.24)
- tm-reinhard hlgs: IMG_3055.hlgs / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (7.76, 2.77)
- tm-reinhard hlgs: IMG_3070.hlgs / iphone-jpeg/IMG_3071.JPEG: original similar (1.32, 1.65), this not matched (4.48, 2.58)
- tm-reinhard hlgs: IMG_3070.hlgs / originals/IMG_3071.HEIC: original similar (1.33, 1.65), this not matched (4.49, 2.59)
- tm-reinhard hlgs: IMG_3071.hlgs / iphone-jpeg/IMG_3070.JPEG: original similar (1.33, 1.66), this not matched (4.45, 2.67)
- tm-reinhard hlgs: IMG_3071.hlgs / originals/IMG_3070.HEIC: original similar (1.33, 1.65), this not matched (4.45, 2.66)
- tm-reinhard pq: IMG_3051.pq / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (3.81, 2.36)
- tm-reinhard pq: IMG_3054.pq / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (8.75, 2.55)
- tm-reinhard pq: IMG_3055.pq / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (6.93, 2.37)
- tm-reinhard pq: IMG_3070.pq / iphone-jpeg/IMG_3071.JPEG: original similar (1.32, 1.65), this not matched (3.23, 2.13)
- tm-reinhard pq: IMG_3070.pq / originals/IMG_3071.HEIC: original similar (1.33, 1.65), this not matched (3.24, 2.13)
- tm-reinhard pq: IMG_3071.pq / iphone-jpeg/IMG_3070.JPEG: original similar (1.33, 1.66), this not matched (3.24, 2.22)
- tm-reinhard pq: IMG_3071.pq / originals/IMG_3070.HEIC: original similar (1.33, 1.65), this not matched (3.25, 2.22)
- wic: hdr hlg: IMG_3050.hlg / originals/IMG_E3050.HEIC: original not matched (2.38, 2.07), this similar (1.60, 1.45)
- wic: hdr hlg: IMG_3054.hlg / originals/IMG_E3054.HEIC: original similar (5.01, 1.84), this not matched (6.93, 2.82)
- wic: hdr pq: IMG_3051.pq / originals/IMG_E3051.HEIC: original similar (0.85, 0.58), this not matched (3.31, 2.67)
- wic: hdr pq: IMG_3055.pq / originals/IMG_E3055.HEIC: original similar (3.93, 1.75), this not matched (5.53, 2.38)
- wic: hdr pq: IMG_3070.pq / iphone-jpeg/IMG_3071.JPEG: original similar (1.32, 1.65), this not matched (3.28, 2.04)
- wic: hdr pq: IMG_3070.pq / originals/IMG_3071.HEIC: original similar (1.33, 1.65), this not matched (3.24, 2.01)
