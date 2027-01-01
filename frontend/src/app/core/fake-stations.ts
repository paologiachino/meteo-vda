import { Station } from './stations.store';

/** For the tests: a made-up station that measured nothing, but for what is given. */
export function station(id: number, given: Partial<Station> = {}): Station {
  return {
    id,
    name: `Stazione ${id}`,
    municipality: null,
    latitude: 45.7,
    longitude: 7.3,
    elevation: 1500,
    parameters: [],
    last: {},
    precipitation: null,
    snowChange24: null,
    snowChange72: null,
    snowLargestStep: null,
    ...given,
  };
}
