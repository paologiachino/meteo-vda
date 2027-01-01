import { Webcam } from './meteo-api.types';

/** For the tests: a made-up webcam with a photo, but for what is given. */
export function webcam(id: string, given: Partial<Webcam> = {}): Webcam {
  return {
    id,
    name: `Webcam ${id}`,
    source: 'LoveVda',
    page_url: 'https://www.lovevda.it/webcam',
    image_url: `https://www.lovevda.it/${id}.jpg`,
    embed_url: null,
    latitude: 45.7,
    longitude: 7.3,
    elevation_m: null,
    ...given,
  };
}

/** One of Panoramica, which is shown in an iframe. */
export function framed(id: string, given: Partial<Webcam> = {}): Webcam {
  return webcam(id, {
    source: 'Panoramica',
    page_url: `https://live.panoramica.it/${id}/`,
    image_url: null,
    embed_url: `https://live.panoramica.it/${id}/?share=1`,
    ...given,
  });
}
