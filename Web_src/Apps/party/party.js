// Party Night: shared state and rules for the TV page and the phone controllers.
// The game lives in the site's shared store: "room" (who's playing, what's happening) and lists for answers, guesses
// and drawing strokes. Whoever starts a game is its game master: their phone moves it along (timers, scoring).
const Party = (() => {
  const TRIVIA = [
    ['Which planet is known as the Red Planet?', ['Venus', 'Mars', 'Jupiter', 'Mercury'], 1],
    ['How many legs does a spider have?', ['6', '8', '10', '12'], 1],
    ['What is the largest ocean on Earth?', ['Atlantic', 'Indian', 'Arctic', 'Pacific'], 3],
    ['Which gas do plants take in from the air?', ['Oxygen', 'Nitrogen', 'Carbon dioxide', 'Helium'], 2],
    ['What is the capital of Japan?', ['Kyoto', 'Osaka', 'Tokyo', 'Sapporo'], 2],
    ['How many minutes are in a day?', ['1,440', '1,240', '2,400', '960'], 0],
    ['Which animal is the tallest in the world?', ['Elephant', 'Giraffe', 'Camel', 'Moose'], 1],
    ['What do bees make?', ['Milk', 'Silk', 'Honey', 'Wax only'], 2],
    ['Which is the smallest prime number?', ['0', '1', '2', '3'], 2],
    ['In which country are the pyramids of Giza?', ['Mexico', 'Egypt', 'Peru', 'Greece'], 1],
    ['What colour do you get mixing blue and yellow?', ['Purple', 'Orange', 'Green', 'Brown'], 2],
    ['How many continents are there?', ['5', '6', '7', '8'], 2],
    ['Which instrument has 88 keys?', ['Organ', 'Piano', 'Accordion', 'Harp'], 1],
    ['What is frozen water called?', ['Steam', 'Ice', 'Dew', 'Fog'], 1],
    ['Which bird is a symbol of peace?', ['Eagle', 'Crow', 'Dove', 'Owl'], 2],
    ['How many sides does a hexagon have?', ['5', '6', '7', '8'], 1],
    ['What is the hardest natural material?', ['Gold', 'Iron', 'Diamond', 'Quartz'], 2],
    ['Which language has the most native speakers?', ['English', 'Spanish', 'Hindi', 'Mandarin Chinese'], 3],
    ['What is the largest mammal?', ['African elephant', 'Blue whale', 'Sperm whale', 'Hippo'], 1],
    ['Which fruit has its seeds on the outside?', ['Strawberry', 'Banana', 'Kiwi', 'Grape'], 0],
    ['How many hours are in a week?', ['148', '168', '178', '186'], 1],
    ['Which organ pumps blood around the body?', ['Lungs', 'Liver', 'Heart', 'Kidneys'], 2],
    ['What do caterpillars turn into?', ['Beetles', 'Butterflies or moths', 'Bees', 'Dragonflies'], 1],
    ['Which is the longest river in South America?', ['Amazon', 'Paraná', 'Orinoco', 'Magdalena'], 0],
    ['What is 9 × 7?', ['56', '63', '72', '67'], 1],
    ['Which season comes after autumn?', ['Spring', 'Summer', 'Winter', 'Monsoon'], 2],
    ['Which sea creature has three hearts?', ['Shark', 'Octopus', 'Jellyfish', 'Starfish'], 1],
    ['What is the main ingredient in guacamole?', ['Tomato', 'Avocado', 'Pea', 'Cucumber'], 1],
    ['Which planet has the most famous rings?', ['Saturn', 'Mars', 'Neptune', 'Venus'], 0],
    ['How many strings does a standard guitar have?', ['4', '5', '6', '7'], 2],
    ['Which country is shaped like a boot?', ['Spain', 'Italy', 'Portugal', 'Greece'], 1],
    ['What do you call a baby kangaroo?', ['Cub', 'Kid', 'Joey', 'Pup'], 2],
    ['Which is the closest star to Earth?', ['Sirius', 'Polaris', 'The Sun', 'Alpha Centauri A'], 2],
    ['What is the boiling point of water at sea level in °C?', ['90', '100', '110', '120'], 1],
    ['Which shape has three sides?', ['Square', 'Pentagon', 'Triangle', 'Circle'], 2],
    ['What do pandas mostly eat?', ['Fish', 'Bamboo', 'Berries', 'Insects'], 1],
    ['Which metal is liquid at room temperature?', ['Mercury', 'Lead', 'Tin', 'Aluminium'], 0],
    ['How many players are on a football (soccer) team on the pitch?', ['9', '10', '11', '12'], 2],
    ['Which vitamin do we get from sunlight?', ['Vitamin A', 'Vitamin C', 'Vitamin D', 'Vitamin K'], 2],
    ['Which is the largest desert in the world?', ['Sahara', 'Gobi', 'Antarctic', 'Arabian'], 2],
    ['What is the capital of Australia?', ['Sydney', 'Melbourne', 'Canberra', 'Perth'], 2],
    ['How many teeth does an adult human usually have?', ['28', '30', '32', '36'], 2],
    ['Which colour is an emerald?', ['Red', 'Blue', 'Green', 'Yellow'], 2],
    ['Which animal is known as the king of the jungle?', ['Tiger', 'Lion', 'Gorilla', 'Leopard'], 1],
    ['What is the square root of 81?', ['7', '8', '9', '11'], 2],
    ['Which month has the fewest days?', ['April', 'June', 'February', 'November'], 2],
  ];
  const WORDS = ['cat', 'house', 'pizza', 'rainbow', 'guitar', 'rocket', 'snowman', 'banana', 'cactus', 'castle', 'dragon', 'umbrella', 'bicycle', 'sunflower', 'octopus', 'volcano', 'robot', 'lighthouse', 'cupcake', 'penguin', 'ghost', 'crown', 'mermaid', 'teapot', 'tornado', 'balloon', 'spider', 'island', 'headphones', 'sandwich', 'butterfly', 'treasure', 'unicorn', 'clock', 'cloud', 'mushroom', 'piano', 'whale', 'campfire', 'skateboard', 'moon', 'hamburger', 'giraffe', 'kite', 'lamp', 'snail', 'tent', 'phone', 'sofa', 'bathtub', 'ice cream', 'witch', 'pirate', 'frog', 'fireworks', 'cookie', 'owl', 'diamond', 'bridge', 'scarf'];
  const COLOURS = ['#e53950', '#2f80ed', '#f2b707', '#27ae60', '#9b51e0', '#f2994a', '#56ccf2', '#eb5ca8'];
  const shuffle = a => { a = [...a]; for (let i = a.length - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)); [a[i], a[j]] = [a[j], a[i]]; } return a; };
  const now = () => Date.now();
  async function room() { return (await Kit.get('room')) || { phase: 'lobby', players: [] }; }
  const setRoom = r => Kit.set('room', r);
  function hint(word, revealed) { return word.split('').map((c, i) => c === ' ' ? '  ' : revealed.includes(i) ? c : '_').join(' '); }
  return { TRIVIA, WORDS, COLOURS, shuffle, now, room, setRoom, hint };
})();
