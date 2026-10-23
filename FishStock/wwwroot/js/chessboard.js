let currentPiece = null;
let whitesMove = true;
const pieceInstances = new Map(); // DOM element -> instance
const boardModel = Array.from({ length: 8 }, () => Array(8).fill(null));
function createPieceObjects() {
    document.querySelectorAll('.piece').forEach(object => {
        const row = Number(object.parentElement.dataset.row);
        const col = Number(object.parentElement.dataset.col);
        const type = object.dataset.typeofpiece;
        let instance;
        switch (type) {
            case 'pawn': instance = new Pawn(object, row, col); break;
            case 'king': instance = new King(object, row, col); break;
            case 'rook': instance = new Rook(object, row, col); break;
            default: instance = new Piece(object, row, col);
        }
        pieceInstances.set(object, instance);
        boardModel[row][col] = instance;
    });
}

createPieceObjects();

document.querySelectorAll('.piece').forEach(piece => {
    piece.addEventListener('mousedown', mouseDownPiece);
    function mouseDownPiece(e) {
        const currentElement = e.currentTarget;
        const movingPiece = pieceInstances.get(currentElement);
        if ((whitesMove && movingPiece.colour === "white") || (!whitesMove && movingPiece.colour === "black")) {
            piece.draggable = true;
            colourSquares(movingPiece);
        }
        else {
            piece.draggable = false;
        }

        piece.addEventListener('dragstart', dragStart);
        function dragStart(e) {
            currentPiece = e.currentTarget;
        }
    }
});

document.querySelectorAll('.square').forEach(square => {
    square.addEventListener('dragover', dragOver);

    function dragOver(e) {
        e.preventDefault();
    }

    square.addEventListener('drop', drop);
    function drop(e) {
        e.preventDefault();
        if (!currentPiece) return;

        const targetSquare = e.currentTarget;
        const finalRow = Number(targetSquare.dataset.row);
        const finalCol = Number(targetSquare.dataset.col);
      

        const movingElement = currentPiece;
        const movingInstance = pieceInstances.get(movingElement);
        const fromCol = movingInstance.currentCol;
        if (!movingInstance) return;
        const targetInstance = boardModel[finalRow][finalCol];

        if (!moveValidation(movingInstance, targetInstance, finalRow, finalCol)) return;       

        capturePiece(targetInstance, finalRow, finalCol);
        updatePosition(movingInstance, finalRow, finalCol, targetSquare);

        if (movingInstance.type === 'king' && Math.abs(finalCol - fromCol) === 2) {
            castle(finalRow, finalCol);
        }
        
        if (canPromote(movingInstance, finalRow)) {
            showPromotion(movingElement, movingInstance);
            return;
        }

    

        resetEnPassent();

        didAPawnDoubleStep(movingInstance);

        currentPiece = null;
        whitesMove = !whitesMove;

        updateEngine();
    }
});
function canPromote(movingInstance, finalRow) {
    return (movingInstance.type === 'pawn' && ((movingInstance.colour === 'white' && finalRow === 7) || (movingInstance.colour === 'black' && finalRow === 0)))
}
function didAPawnDoubleStep(movingInstance) {
    if (movingInstance.doubleStep) {
        movingInstance.enPassentCurrent = true;
    }
}
function capturePiece(targetInstance, finalRow, finalCol) {
    if (targetInstance) {
        boardModel[finalRow][finalCol] = null;
        pieceInstances.delete(targetInstance.element);
        if (targetInstance.element && targetInstance.element.parentElement) {
            targetInstance.element.remove();
        }
    }
}
function updatePosition(movingInstance, finalRow, finalCol, targetSquare) {
    // clear origin in model
    boardModel[movingInstance.currentRow][movingInstance.currentCol] = null;

    // update the instance coordinates
    movingInstance.setPosition(finalRow, finalCol);

    // place instance in model
    boardModel[finalRow][finalCol] = movingInstance;

    // update visual model
    targetSquare.appendChild(movingInstance.element);

    if (movingInstance.isFirstMove) {
        movingInstance.isFirstMove = false;
    }
}
function castle(row, kingCol) {
    const shortCastle = kingCol === 6;
    const rook = boardModel[row][shortCastle ? 7 : 0];
    const rookCol = shortCastle ? 5 : 3;
    const square = document.querySelector(`.square[data-row="${row}"][data-col="${rookCol}"]`);
    updatePosition(rook, row, rookCol, square);
}
function resetEnPassent() {
    for (const [, instance] of pieceInstances) {
        if (instance && instance.type === "pawn") {
            instance.enPassentCurrent = false;
        }
    }
}
function colourSquares(movingInstance) {
    clearHighlights();

    const originSquare = movingInstance.element.parentElement;
    if (originSquare) originSquare.classList.add('highlight');
    movingInstance.element.classList.add('highlight');
}
function clearHighlights() {
    document.querySelectorAll('.square.highlight').forEach(sq => sq.classList.remove('highlight'));
    document.querySelectorAll('.piece.highlight').forEach(sq => sq.classList.remove('highlight'));
}
function moveValidation(selectedPiece, targetPiece, finalRow, finalCol) {
    if (!selectedPiece) return false;
    if (targetPiece && (targetPiece.colour === selectedPiece.colour)) return false;
    if (selectedPiece.type === 'bishop') {
        return selectedPiece.bishopMove(finalRow, finalCol, boardModel);
    }
    if (selectedPiece.type === 'pawn') {
        return selectedPiece.pawnMove(finalRow, finalCol, boardModel) || selectedPiece.enPassent(finalRow, finalCol, boardModel);
    }
    if (selectedPiece.type === 'knight') {
        return selectedPiece.knightMove(finalRow, finalCol);
    }
    if (selectedPiece.type === 'queen') {
        return selectedPiece.queenMove(finalRow, finalCol, boardModel); 
    }
    if (selectedPiece.type === 'rook') {
        return selectedPiece.rookMove(finalRow, finalCol, boardModel, false);
    }
    if (selectedPiece.type === 'king') {
        return selectedPiece.kingMove(finalRow, finalCol) || selectedPiece.canCastle(finalRow, finalCol, boardModel)
    }
    return false;
}

function showPromotion(movingElement, movingInstance) {
    console.log('showPromotion called for', movingInstance);
    const overlay = document.createElement('div');
    overlay.className = 'promo-overlay';
    const box = document.createElement('div');
    box.className = 'promo-box';

    const choices = ['queen', 'rook', 'bishop', 'knight'];
    const colourSuffix = movingInstance.colour === 'white' ? 'w' : 'b';

    choices.forEach(choice => {
        const btn = document.createElement('div');
        btn.className = 'promo-choice';
        const img = document.createElement('img');
        img.src = `/images/${choice}-${colourSuffix}.svg`;
        img.alt = choice;
        btn.appendChild(img);

        btn.addEventListener('click', () => {
            applyPromotion(movingElement, movingInstance, choice);
            overlay.remove();
        });

        box.appendChild(btn);
    });

    overlay.appendChild(box);
    document.body.appendChild(overlay);
}
function applyPromotion(movingElement, movingInstance, choice) {

    movingElement.dataset.typeofpiece = choice;
    const colourSuffix = movingInstance.colour === 'white' ? 'w' : 'b';
    movingElement.src = `/images/${choice}-${colourSuffix}.svg`;


    const promoted = new Piece(movingElement, movingInstance.currentRow, movingInstance.currentCol);

    promoted.type = choice;

    pieceInstances.set(movingElement, promoted);

    boardModel[promoted.currentRow][promoted.currentCol] = promoted;

    resetEnPassent();

    currentPiece = null;
    whitesMove = !whitesMove;
    updateEngine(); 
}

async function updateEngine() {

    const pieces = [];
    for (const [element, instance] of pieceInstances) {
        pieces.push({
            type: instance.type,
            colour: instance.colour,
            currentRow: instance.currentRow,
            currentCol: instance.currentCol,
            isFirstMove: !!instance.isFirstMove,
            enPassantVulnerable: !!instance.enPassentCurrent,
            shortCastled: instance.shortCastled,
            longCastled: instance.longCastled
        });
    }
    try {
        const response = await fetch('/api/gamestate', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(pieces)
        });
        const data = await response.json();
        console.log('Engine response', data);
    } catch (err) {
        console.error('Engine send failed', err);
    }
}
