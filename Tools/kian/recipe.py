BASE = {
 "macrodetails/caucasian-male-young": 1.0,
 "macrodetails/universal-male-young-averagemuscle-averageweight": .45, "macrodetails/universal-male-young-maxmuscle-averageweight": .40, "macrodetails/universal-male-young-averagemuscle-minweight": .15,
 "macrodetails/height/male-young-averagemuscle-averageweight-maxheight": .30,
 "macrodetails/proportions/male-young-averagemuscle-averageweight-idealproportions": .85,
 "torso/torso-vshape-incr": .45, "torso/torso-scale-horiz-incr": .10, "neck/neck-scale-horiz-incr": .25,
}
FACES = {
 "A": {"head/head-oval": .35, "head/head-square": .22, "head/head-fat-decr": .28, "head/head-scale-horiz-decr": .08,
   "cheek/@-cheek-bones-incr": .42, "cheek/@-cheek-volume-decr": .12,
   "nose/nose-scale-depth-decr": .22, "nose/nose-width1-decr": .35, "nose/nose-width2-decr": .30, "nose/nose-width3-decr": .22, "nose/nose-point-width-decr": .25, "nose/nose-flaring-decr": .2, "nose/nose-scale-vert-decr": .10,
   "eyebrows/eyebrows-trans-down": .25, "eyebrows/eyebrows-trans-forward": .15, "eyebrows/eyebrows-angle-up": .15,
   "eyes/@-eye-scale-incr": .22, "eyes/@-eye-corner2-up": .28, "eyes/@-eye-bag-decr": .4, "eyes/@-eye-height2-incr": .12, "eyes/@-eye-eyefold-up": .15,
   "chin/chin-width-incr": .22, "chin/chin-prominent-incr": .20, "chin/chin-bones-incr": .32, "chin/chin-cleft-incr": .10,
   "mouth/mouth-lowerlip-volume-incr": .18, "mouth/mouth-upperlip-volume-incr": .10, "mouth/mouth-cupidsbow-incr": .25, "mouth/mouth-angles-up": .05},
}
FACES["A"].update({
   # Hunter eyes: long, deep, tilted up at the outside, the upper lid out of sight, the brow close over them.
   "eyes/@-eye-corner2-up": .72, "eyes/@-eye-corner1-down": .40, "eyes/@-eye-height1-incr": .30, "eyes/@-eye-height2-incr": .46, "eyes/@-eye-height3-incr": .34,
   "eyes/@-eye-eyefold-up": .0, "eyes/@-eye-eyefold-down": .0, "eyes/@-eye-push2-in": .12, "eyes/@-eye-scale-incr": .62,
   "eyebrows/eyebrows-trans-down": 1.0, "eyebrows/eyebrows-trans-forward": .55, "eyebrows/eyebrows-angle-up": .30,
   # And a jaw.
   "chin/chin-bones-incr": .55, "chin/chin-width-incr": .28, "chin/chin-prominent-incr": .26, "head/head-square": .30, "head/head-fat-decr": .42, "neck/neck-double-decr": .5, 
   # A flat bone under the eye, and a little flesh below it, so the face is one even shape down to the jaw.
   "cheek/@-cheek-bones-incr": -.30, "cheek/@-cheek-volume-decr": .0, "cheek/@-cheek-volume-incr": .04, "head/head-fat-decr": .44,
})
KIAN = {**BASE, **FACES["A"]}
