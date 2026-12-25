WE WHO REMAIN app icon (Dec 21): white background, dark-blue "STRIKE" in original jagged lightning-bolt lettering
(the I is a bolt) with a neon-green border, inside a 3D rounded frame running dark blue into dark purple.

  pip install numpy cairocffi pillow shapely
  python make_icon.py <out_dir>

Writes icon.png (square), icon_adaptive_bg.png (white) + icon_adaptive_fg.png (frame + word, sized so the frame
fits any launcher mask, circle included), icon_round.png (Android 7.1 round launchers) and icon_play_512.png
(upload this one as the Play Console app icon). Copy the first four into Assets/NeonStrike/Art/Icon/.
