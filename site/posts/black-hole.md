---
title: The black hole on this site isn't a video
date: 2026-12-22
author: michael
summary: Your graphics card follows light around it, one pixel at a time. Here's how that works.
image: /shots/hole.webp
alt: A black hole with a glowing orange disk bent over the top of it.
---
The black hole behind this page is drawn live by your graphics card. There's no video and no 3D model, just one small program that runs once for every pixel.

## Following the light backwards

For each pixel, the program sends a ray from the camera into space and asks where it ends up. Normally that's a straight line. Near a black hole it isn't, because gravity bends light.

So the ray moves in small steps, up to 110 of them. At every step it gets pulled a little towards the hole, and the closer it is, the harder it's pulled. In the code that's one line:

```glsl
ray -= 1.5 * h2 * at / pow(r, 5.) * s; at += ray * s;
```

Then one of three things happens. The ray falls in, and the pixel is black. It passes through the glowing disk and picks up its colour. Or it escapes, and shows the stars in the direction it ended up going.

## Why there's a ring over the top

A disk around a planet would disappear behind it. Here you can see the back of the disk above the hole, because light from behind gets bent over the top and into the camera.

Nobody drew that arch. It appears by itself once the light bends.

## Why one side is brighter

The gas in the disk moves at a good part of the speed of light. On one side it's coming towards you, and that makes it look brighter. On the other side it's moving away and looks dimmer.

## Keeping it fast

110 steps for every pixel adds up, so there are a few shortcuts:

- Rays that pass far from the hole skip the steps and get one small bend.
- If your graphics card can't keep up, the resolution drops until scrolling is smooth again.
- It stops when you switch to another tab, and "Pause motion" at the bottom of the page freezes it.

[Our app](/app) has its own version of the same black hole, and it rests while you're in a game.

The code is in [space.js](https://github.com/mixutin/mixutin-workshop/blob/main/site/public/space.js), and it's free to use.
