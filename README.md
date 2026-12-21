# ChessUno

[Українська](#українська) · [English](#english)

## Українська

ChessUno — шахи для двох із картами UNO. На початку кожної серії відкривається карта. Якщо випала трійка, ти можеш зробити три ходи поспіль. Якщо вже першим ходом даєш шах, серія одразу закінчується. Суперник має один хід на захист без карти.

Спеціальні карти дозволяють змусити суперника пропустити хід, помінятися з ним сторонами або додати фігуру на дошку. Мета гри — поставити мат.

У гілці `main` є сервер і Swagger. Щоб зіграти в браузері, перейди на `test/frontend`. Після запуску створи кімнату й надішли супернику її код.

## English

ChessUno is a two-player chess game with UNO cards. A card is revealed at the start of each turn. Draw a three and you can make three moves in a row. Give check on your first move and your turn ends immediately. Your opponent gets one move to escape check without drawing a card.

Special cards let you skip your opponent’s turn, switch sides, or add a piece to the board. The goal is to deliver checkmate.

The `main` branch contains the server and Swagger UI. Switch to `test/frontend` to play in a browser. Once the game is running, create a room and send your opponent the room code.
