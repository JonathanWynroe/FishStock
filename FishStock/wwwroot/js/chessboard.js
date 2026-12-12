let currentPiece = null;
let whitesMove = true;
let enPassantPawn = null; // the pawn that just double-stepped, if any
let whiteInCheck = false;
let blackInCheck = false;
let doubleCheck = false;
let kingsTouching = false;
const pieceInstances = new Map(); // DOM element -> instance
const boardModel = Array.from({ length: 8 }, () => Array(8).fill(null));

function createPieceObjects() {
    document.querySelectorAll('.piece').forEach(object => {
        const row = Number(object.parentElement.dataset.row);
        const col = Number(object.parentElement.dataset.col);
        let instance;
        switch (object.dataset.typeofpiece) {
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
    piece.addEventListener('mousedown', e => {
        const movingPiece = pieceInstances.get(e.currentTarget);
        piece.draggable = (whitesMove && movingPiece.colour === 'white') ||
            (!whitesMove && movingPiece.colour === 'black');
    });

    piece.addEventListener('dragstart', e => {
        currentPiece = e.currentTarget;
    });

    piece.addEventListener('dragend', () => {
        currentPiece = null;
    });
});

document.querySelectorAll('.square').forEach(square => {
    square.addEventListener('dragover', e => e.preventDefault());
    square.addEventListener('drop', drop);
});

async function drop(e) {
    e.preventDefault();
    if (!currentPiece) return;

    const targetSquare = e.currentTarget;
    const finalRow = Number(targetSquare.dataset.row);
    const finalCol = Number(targetSquare.dataset.col);

    const movingInstance = pieceInstances.get(currentPiece);
    if (!movingInstance) return;

    const fromRow = movingInstance.currentRow;
    const fromCol = movingInstance.currentCol;
    const targetInstance = boardModel[finalRow][finalCol];

    if (!defaultMoveValidation(movingInstance, targetInstance, finalRow, finalCol)) return;
    if (!doubleCheckMoveValidation(movingInstance)) return false;
    // Castling: can't castle out of check, or across an attacked square
    if (movingInstance.type === 'king' && Math.abs(finalCol - fromCol) === 2) {
        if (movingInstance.colour === 'white' ? whiteInCheck : blackInCheck) return;
        const passCol = (fromCol + finalCol) / 2;
        if (!(await inCheckMoveValidation(movingInstance, null, finalRow, passCol))) return;
    }

    if (!(await inCheckMoveValidation(movingInstance, targetInstance, finalRow, finalCol))) return;
    // A pawn moving diagonally onto an empty square is en passant:
    // the captured pawn sits beside it, on the pawn's starting row.
    let captured = targetInstance;
    if (movingInstance.type === 'pawn' && !targetInstance && finalCol !== fromCol) {
        captured = boardModel[fromRow][finalCol];
    }

    capturePiece(captured);
    updatePosition(movingInstance, finalRow, finalCol, targetSquare);
    highlightMove(fromRow, fromCol, finalRow, finalCol);

    if (movingInstance.type === 'king' && Math.abs(finalCol - fromCol) === 2) {
        castle(finalRow, finalCol);
    }

    if (canPromote(movingInstance, finalRow)) {
        showPromotion(movingInstance);
        return;
    }

    const doubleStepped = movingInstance.type === 'pawn' && Math.abs(finalRow - fromRow) === 2;
    endTurn(doubleStepped ? movingInstance : null);
}
function endTurn(doubleSteppedPawn = null) {
    enPassantPawn = doubleSteppedPawn;
    currentPiece = null;
    whitesMove = !whitesMove;
    updateEngine();
}
function canPromote(movingInstance, finalRow) {
    return movingInstance.type === 'pawn' &&
        ((movingInstance.colour === 'white' && finalRow === 7) ||
            (movingInstance.colour === 'black' && finalRow === 0));
}
function capturePiece(targetInstance) {
    if (!targetInstance) return;
    boardModel[targetInstance.currentRow][targetInstance.currentCol] = null;
    pieceInstances.delete(targetInstance.element);
    targetInstance.element.remove();
}
function updatePosition(movingInstance, finalRow, finalCol, targetSquare) {
    boardModel[movingInstance.currentRow][movingInstance.currentCol] = null;
    movingInstance.setPosition(finalRow, finalCol);
    boardModel[finalRow][finalCol] = movingInstance;
    targetSquare.appendChild(movingInstance.element);
    movingInstance.isFirstMove = false;
}
function castle(row, kingCol) {
    const shortCastle = kingCol === 6;
    const rook = boardModel[row][shortCastle ? 7 : 0];
    const rookCol = shortCastle ? 5 : 3;
    const square = document.querySelector(`.square[data-row="${row}"][data-col="${rookCol}"]`);
    updatePosition(rook, row, rookCol, square);
}
function defaultMoveValidation(selectedPiece, targetPiece, finalRow, finalCol) {
    if (targetPiece && targetPiece.colour === selectedPiece.colour) return false;
    if (targetPiece && targetPiece.type === 'king') return false;
    switch (selectedPiece.type) {
        case 'bishop': return selectedPiece.bishopMove(finalRow, finalCol, boardModel);
        case 'pawn': return selectedPiece.pawnMove(finalRow, finalCol, boardModel) ||
            selectedPiece.enPassent(finalRow, finalCol, boardModel);
        case 'knight': return selectedPiece.knightMove(finalRow, finalCol);
        case 'queen': return selectedPiece.queenMove(finalRow, finalCol, boardModel);
        case 'rook': return selectedPiece.rookMove(finalRow, finalCol, boardModel);
        case 'king': return selectedPiece.kingMove(finalRow, finalCol) ||
            selectedPiece.canCastle(finalRow, finalCol, boardModel);
        default: return false;
    }
}
async function inCheckMoveValidation(movingInstance, targetInstance, finalRow, finalCol) {
    // Save current state
    const originalRow = movingInstance.currentRow;
    const originalCol = movingInstance.currentCol;
    const oldDoubleCheck = doubleCheck;
    const oldWhiteInCheck = whiteInCheck;
    const oldBlackInCheck = blackInCheck;

    // En passant,the pawn that gets captured is beside us, not on the target square
    let captured = targetInstance;
    let capturedRow = finalRow;
    if (movingInstance.type === 'pawn' && !targetInstance && finalCol !== originalCol) {
        captured = boardModel[originalRow][finalCol];
        capturedRow = originalRow;
    }

    // Set up the temporary board
    boardModel[originalRow][originalCol] = null;
    if (captured) {
        boardModel[capturedRow][finalCol] = null;
        pieceInstances.delete(captured.element);
    }
    boardModel[finalRow][finalCol] = movingInstance;
    movingInstance.setPosition(finalRow, finalCol);

    await updateEngine();

    // Check if anything illegal happened
    const myKingInCheck = movingInstance.colour === 'white' ? whiteInCheck : blackInCheck;
    const illegal = myKingInCheck || kingsTouching;

    // Revert everything after the checls
    doubleCheck = oldDoubleCheck;
    whiteInCheck = oldWhiteInCheck;
    blackInCheck = oldBlackInCheck;
    boardModel[finalRow][finalCol] = null;
    boardModel[originalRow][originalCol] = movingInstance;
    if (captured) {
        boardModel[capturedRow][finalCol] = captured;
        pieceInstances.set(captured.element, captured);
    }
    movingInstance.setPosition(originalRow, originalCol);

    return !illegal;
}

function doubleCheckMoveValidation(selectedPiece) {
    if (doubleCheck && selectedPiece.type !== 'king') return false;
    return true;
}
function highlightMove(fromRow, fromCol, toRow, toCol) {
    clearHighlights();
    for (const [r, c] of [[fromRow, fromCol], [toRow, toCol]]) {
        document.querySelector(`.square[data-row="${r}"][data-col="${c}"]`).classList.add('highlight');
    }
}
function clearHighlights() {
    document.querySelectorAll('.square.highlight').forEach(sq => sq.classList.remove('highlight'));
}
function showPromotion(movingInstance) {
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
            applyPromotion(movingInstance, choice);
            overlay.remove();
        });

        box.appendChild(btn);
    });

    overlay.appendChild(box);
    document.body.appendChild(overlay);
}
function applyPromotion(movingInstance, choice) {
    const element = movingInstance.element;
    const colourSuffix = movingInstance.colour === 'white' ? 'w' : 'b';

    element.dataset.typeofpiece = choice;
    element.src = `/images/${choice}-${colourSuffix}.svg`;

    let promoted;
    if (choice === 'rook') {
        promoted = new Rook(element, movingInstance.currentRow, movingInstance.currentCol);
        promoted.isFirstMove = false; // a promoted rook can't castle
    } else {
        promoted = new Piece(element, movingInstance.currentRow, movingInstance.currentCol);
    }

    pieceInstances.set(element, promoted);
    boardModel[promoted.currentRow][promoted.currentCol] = promoted;

    endTurn();
}
async function updateEngine() {
    const pieces = [];
    for (const instance of pieceInstances.values()) {
        pieces.push({
            type: instance.type,
            colour: instance.colour,
            currentRow: instance.currentRow,
            currentCol: instance.currentCol,
            isFirstMove: !!instance.isFirstMove,
            enPassantVulnerable: instance === enPassantPawn
        });
    }
    try {
        const response = await fetch('/api/gamestate', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ sideToMove: whitesMove ? 'white' : 'black', pieces: pieces })
        });
        const data = await response.json();
        whiteInCheck = data.whiteInCheck;
        blackInCheck = data.blackInCheck;
        doubleCheck = data.doubleCheck;
        kingsTouching = data.areKingsTouching;
        console.log('Engine response', data);
    } catch (err) {
        console.error('Engine send failed', err);
    }
}