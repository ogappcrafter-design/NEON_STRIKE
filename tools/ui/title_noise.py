# The title effect's tiling noise: python3 title_noise.py <title_noise.png>
import numpy as np, cv2
rng=np.random.default_rng(11); N=256
def tile(f0):
    out=np.zeros((N,N)); 
    fy=np.fft.fftfreq(N)*N; k=np.hypot(*np.meshgrid(fy,fy))
    F=np.fft.fft2(rng.normal(size=(N,N))); k0=np.maximum(k,1)
    a=np.real(np.fft.ifft2(F*(1/k0**1.35)*np.exp(-(k/60)**2)*(k>=f0)))
    r=a.argsort(axis=None).argsort().reshape(N,N)/(N*N-1)       # flat histogram: thresholds mean what they say
    return r
cv2.imwrite(__import__('sys').argv[1],(np.dstack([tile(1),tile(2),tile(1)])*255).astype(np.uint8))
