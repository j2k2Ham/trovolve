# Issue #92: HDR photos tone-mapped

88 HDR files or renderings; routes: magick.

Each row: an HDR copy (PQ or HLG) of each stand-in photo with a gain map, read one way. Columns: how many read; same-capture pairs over 0.40 (against the original and against the iPhone JPEG); duplicates found of the original and of the JPEG; the median and largest affLuma to the original and to the JPEG; how many verdicts against every other picture differ from Magick.NET's verdict on the original; sharpness against the original, median and the furthest off.

| Route | Read | Over 0.40 | Original: duplicate / similar / not matched | Duplicate of JPEG | affLuma to original (median, max) | affLuma to JPEG (median, max) | Verdicts unlike the original's | Sharpness / original |
|---|---|---|---|---|---|---|---|---|
| as decoded hlg | 4/4 | 8 | 0 / 4 / 0 | 0/4 | 2.554, 3.022 | 2.542, 3.031 | 0 of 24 | 0.629, 0.469 |
| as decoded pq | 4/4 | 8 | 0 / 0 / 4 | 0/4 | 6.625, 7.012 | 6.624, 6.997 | 0 of 24 | 0.248, 0.181 |
| tm-bt2390 hlg | 4/4 | 8 | 0 / 4 / 0 | 0/4 | 1.802, 2.042 | 1.809, 2.061 | 0 of 24 | 0.914, 0.884 |
| tm-bt2390 hlgs | 4/4 | 8 | 0 / 4 / 0 | 0/4 | 2.282, 2.804 | 2.270, 2.801 | 0 of 24 | 0.900, 0.648 |
| tm-bt2390 pq | 4/4 | 8 | 0 / 4 / 0 | 0/4 | 2.255, 2.763 | 2.245, 2.761 | 0 of 24 | 0.900, 0.650 |
| tm-bt2446a hlg | 4/4 | 8 | 0 / 4 / 0 | 0/4 | 0.710, 0.748 | 0.718, 0.758 | 0 of 24 | 0.465, 0.459 |
| tm-bt2446a hlgs | 4/4 | 8 | 0 / 4 / 0 | 0/4 | 1.949, 1.988 | 1.936, 1.988 | 0 of 24 | 0.453, 0.363 |
| tm-bt2446a pq | 4/4 | 8 | 0 / 4 / 0 | 0/4 | 1.925, 1.972 | 1.911, 1.971 | 0 of 24 | 0.452, 0.363 |
| tm-clip hlg | 4/4 | 8 | 0 / 4 / 0 | 0/4 | 2.601, 2.733 | 2.600, 2.748 | 0 of 24 | 1.021, 1.223 |
| tm-clip hlgs | 4/4 | 0 | 4 / 0 / 0 | 4/4 | 0.194, 0.225 | 0.205, 0.224 | 0 of 24 | 0.976, 0.967 |
| tm-clip pq | 4/4 | 0 | 4 / 0 / 0 | 4/4 | 0.193, 0.198 | 0.213, 0.221 | 0 of 24 | 0.977, 0.969 |
| tm-clip8 hlg | 4/4 | 8 | 0 / 4 / 0 | 0/4 | 2.613, 2.744 | 2.611, 2.758 | 0 of 24 | 1.021, 1.223 |
| tm-clip8 hlgs | 4/4 | 0 | 4 / 0 / 0 | 4/4 | 0.192, 0.220 | 0.203, 0.221 | 0 of 24 | 0.976, 0.966 |
| tm-clip8 pq | 4/4 | 0 | 4 / 0 / 0 | 4/4 | 0.188, 0.210 | 0.208, 0.230 | 0 of 24 | 0.977, 0.968 |
| tm-hlgsdr hlg | 4/4 | 8 | 0 / 4 / 0 | 0/4 | 2.091, 2.197 | 2.096, 2.212 | 0 of 24 | 0.676, 0.527 |
| tm-hlgsdr hlgs | 4/4 | 8 | 0 / 4 / 0 | 0/4 | 2.091, 2.197 | 2.096, 2.212 | 0 of 24 | 0.676, 0.527 |
| tm-knee hlg | 4/4 | 8 | 0 / 4 / 0 | 0/4 | 2.179, 2.646 | 2.180, 2.660 | 0 of 24 | 1.016, 1.125 |
| tm-knee hlgs | 4/4 | 6 | 1 / 3 / 0 | 1/4 | 0.920, 1.046 | 0.911, 1.047 | 0 of 24 | 0.963, 0.856 |
| tm-knee pq | 4/4 | 6 | 1 / 3 / 0 | 1/4 | 0.891, 0.994 | 0.886, 0.994 | 0 of 24 | 0.964, 0.859 |
| tm-reinhard hlg | 4/4 | 8 | 0 / 4 / 0 | 0/4 | 2.432, 2.807 | 2.429, 2.818 | 0 of 24 | 0.694, 0.471 |
| tm-reinhard hlgs | 4/4 | 8 | 0 / 1 / 3 | 0/4 | 4.592, 4.960 | 4.590, 4.970 | 0 of 24 | 0.643, 0.351 |
| tm-reinhard pq | 4/4 | 8 | 0 / 1 / 3 | 0/4 | 4.562, 4.949 | 4.560, 4.958 | 0 of 24 | 0.645, 0.351 |

## PQ and HLG copies of one capture, through one route

| Route | Pairs | affLuma (median, max) | Duplicates |
|---|---|---|---|
| hdr, pq / hlg | 4 | 5.054, 6.207 | 0 |
| tm-bt2390, pq / hlg | 4 | 2.827, 3.080 | 0 |
| tm-bt2390, pq / hlgs | 4 | 0.207, 0.225 | 2 |
| tm-bt2446a, pq / hlg | 4 | 1.695, 1.889 | 0 |
| tm-bt2446a, pq / hlgs | 4 | 0.182, 0.185 | 4 |
| tm-clip, pq / hlg | 4 | 2.570, 2.712 | 0 |
| tm-clip, pq / hlgs | 4 | 0.211, 0.225 | 2 |
| tm-clip8, pq / hlg | 4 | 2.583, 2.724 | 0 |
| tm-clip8, pq / hlgs | 4 | 0.208, 0.232 | 2 |
| tm-knee, pq / hlg | 4 | 2.762, 2.824 | 0 |
| tm-knee, pq / hlgs | 4 | 0.208, 0.219 | 2 |
| tm-reinhard, pq / hlg | 4 | 2.197, 2.675 | 0 |
| tm-reinhard, pq / hlgs | 4 | 0.183, 0.196 | 4 |

## Details

