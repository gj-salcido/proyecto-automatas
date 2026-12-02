; ============================================================================
;  NanoRB -> 8086 (EMU8086)       programa: extendido
;  whole = entero de 16 bits con signo | dec = punto fijo, valor x10 (3.5 -> 35)
; ============================================================================
.model small
.stack 100h

.data
    ; --- variables de usuario (orden de declaracion) ---
    v_a            dw 0          ; 0000h  whole a
    v_b            dw 0          ; 0002h  whole b
    v_x            dw 0          ; 0004h  dec x
    v_y            dw 0          ; 0006h  dec y
    ; --- temporales del compilador ---
    t1             dw 0          ; 0008h  whole
    t2             dw 0          ; 000Ah  whole
    t3             dw 0          ; 000Ch  whole
    t4             dw 0          ; 000Eh  whole
    t5             dw 0          ; 0010h  dec
    t6             dw 0          ; 0012h  dec
    t7             dw 0          ; 0014h  dec
    t8             dw 0          ; 0016h  dec
    t9             dw 0          ; 0018h  whole
    t10            dw 0          ; 001Ah  whole
    t11            dw 0          ; 001Ch  whole
    t12            dw 0          ; 001Eh  whole
    t13            dw 0          ; 0020h  dec
    ; --- cadenas de puts (terminadas en 0) ---
    msg1           db 'Escribe un entero: ', 0
    msg2           db 'Escribe un real: ', 0
    msg3           db 'b = ', 0
    msg4           db 'y = ', 0
    msg5           db 'negativo', 0
    msg6           db 'cero', 0
    msg7           db 'positivo', 0
    msg8           db 'x final = ', 0

.code
main proc
    ; Prologo: inicializa el segmento de datos
    mov ax, @data
    mov ds, ax
    ; (1) (print, "Escribe un entero: ", _, _)
    mov dx, offset msg1
    call PRINT_STR
    ; (2) (println, _, _, _)
    call PRINT_NL
    ; (3) (read, _, _, a)
    call READ_INT
    mov v_a, ax
    ; (4) (print, "Escribe un real: ", _, _)
    mov dx, offset msg2
    call PRINT_STR
    ; (5) (println, _, _, _)
    call PRINT_NL
    ; (6) (read, _, _, x)
    call READ_REAL
    mov v_x, ax
    ; (7) (+, a, 3, t1)
    mov ax, v_a
    add ax, 3
    mov t1, ax
    ; (8) (*, t1, 2, t2)
    mov ax, t1
    mov bx, 2
    imul bx
    mov t2, ax
    ; (9) (/, a, 2, t3)
    mov ax, v_a
    cwd
    mov bx, 2
    idiv bx
    mov t3, ax
    ; (10) (-, t2, t3, t4)
    mov ax, t2
    sub ax, t3
    mov t4, ax
    ; (11) (=, t4, _, b)
    mov ax, t4
    mov v_b, ax
    ; (12) (int2float, 2, _, t5)
    mov t5, 20
    ; (13) (*, x, t5, t6)
    mov ax, v_x
    mov bx, t5
    imul bx
    mov bx, 10
    idiv bx
    mov t6, ax
    ; (14) (int2float, a, _, t7)
    mov ax, v_a
    mov bx, 10
    imul bx
    mov t7, ax
    ; (15) (+, t6, t7, t8)
    mov ax, t6
    add ax, t7
    mov t8, ax
    ; (16) (=, t8, _, y)
    mov ax, t8
    mov v_y, ax
    ; (17) (print, "b = ", _, _)
    mov dx, offset msg3
    call PRINT_STR
    ; (18) (print, b, _, _)
    mov ax, v_b
    call PRINT_INT
    ; (19) (println, _, _, _)
    call PRINT_NL
    ; (20) (print, "y = ", _, _)
    mov dx, offset msg4
    call PRINT_STR
    ; (21) (print, y, _, _)
    mov ax, v_y
    call PRINT_REAL
    ; (22) (println, _, _, _)
    call PRINT_NL
    ; (23) (<, a, 0, t9)
    mov ax, v_a
    cmp ax, 0
    jl cierto1
    mov t9, 0
    jmp finc1
cierto1:
    mov t9, 1
finc1:
    ; (24) (if_false, t9, L2, _)
    cmp t9, 0
    jne sigue2
    jmp L2
sigue2:
    ; (25) (print, "negativo", _, _)
    mov dx, offset msg5
    call PRINT_STR
    ; (26) (println, _, _, _)
    call PRINT_NL
    ; (27) (goto, L1, _, _)
    jmp L1
    ; (28) (label, L2, _, _)
L2:
    ; (29) (==, a, 0, t10)
    mov ax, v_a
    cmp ax, 0
    je cierto3
    mov t10, 0
    jmp finc3
cierto3:
    mov t10, 1
finc3:
    ; (30) (if_false, t10, L3, _)
    cmp t10, 0
    jne sigue4
    jmp L3
sigue4:
    ; (31) (print, "cero", _, _)
    mov dx, offset msg6
    call PRINT_STR
    ; (32) (println, _, _, _)
    call PRINT_NL
    ; (33) (goto, L1, _, _)
    jmp L1
    ; (34) (label, L3, _, _)
L3:
    ; (35) (print, "positivo", _, _)
    mov dx, offset msg7
    call PRINT_STR
    ; (36) (println, _, _, _)
    call PRINT_NL
    ; (37) (label, L1, _, _)
L1:
    ; (38) (label, L4, _, _)
L4:
    ; (39) (>, a, 0, t11)
    mov ax, v_a
    cmp ax, 0
    jg cierto5
    mov t11, 0
    jmp finc5
cierto5:
    mov t11, 1
finc5:
    ; (40) (if_false, t11, L5, _)
    cmp t11, 0
    jne sigue6
    jmp L5
sigue6:
    ; (41) (-, a, 1, t12)
    mov ax, v_a
    sub ax, 1
    mov t12, ax
    ; (42) (=, t12, _, a)
    mov ax, t12
    mov v_a, ax
    ; (43) (/, x, 2.0, t13)
    mov ax, v_x
    mov bx, 10
    imul bx
    mov bx, 20
    idiv bx
    mov t13, ax
    ; (44) (=, t13, _, x)
    mov ax, t13
    mov v_x, ax
    ; (45) (goto, L4, _, _)
    jmp L4
    ; (46) (label, L5, _, _)
L5:
    ; (47) (print, "x final = ", _, _)
    mov dx, offset msg8
    call PRINT_STR
    ; (48) (print, x, _, _)
    mov ax, v_x
    call PRINT_REAL
    ; (49) (println, _, _, _)
    call PRINT_NL
    ; Epilogo: regresa al sistema operativo
    mov ax, 4C00h
    int 21h
main endp

; ============================================================================
;  BIBLIOTECA DE ENTRADA / SALIDA  (INT 21h)
; ============================================================================

; PRINT_CHAR: imprime el caracter que esta en DL
PRINT_CHAR proc
    push ax
    mov ah, 02h
    int 21h
    pop ax
    ret
PRINT_CHAR endp

; PRINT_NL: imprime CR LF
PRINT_NL proc
    push dx
    mov dl, 0Dh
    call PRINT_CHAR
    mov dl, 0Ah
    call PRINT_CHAR
    pop dx
    ret
PRINT_NL endp

; PRINT_STR: imprime la cadena terminada en 0 cuyo offset esta en DX
; (no se usa la funcion 09h porque termina en '$' y una cadena de NanoRB puede contener '$')
PRINT_STR proc
    push ax
    push dx
    push si
    mov si, dx
PS_LOOP:
    mov dl, [si]
    cmp dl, 0
    je PS_FIN
    call PRINT_CHAR
    inc si
    jmp PS_LOOP
PS_FIN:
    pop si
    pop dx
    pop ax
    ret
PRINT_STR endp

; PRINT_UINT: imprime AX como entero SIN signo
PRINT_UINT proc
    push ax
    push bx
    push cx
    push dx
    xor cx, cx
    mov bx, 10
PU_DIV:
    xor dx, dx
    div bx
    push dx
    inc cx
    test ax, ax
    jnz PU_DIV
PU_OUT:
    pop dx
    add dl, '0'
    call PRINT_CHAR
    loop PU_OUT
    pop dx
    pop cx
    pop bx
    pop ax
    ret
PRINT_UINT endp

; PRINT_INT: imprime AX como entero CON signo (whole)
PRINT_INT proc
    push ax
    test ax, ax
    jns PI_POS
    push dx
    mov dl, '-'
    call PRINT_CHAR
    pop dx
    neg ax
PI_POS:
    call PRINT_UINT
    pop ax
    ret
PRINT_INT endp

; PRINT_REAL: imprime AX (valor x10 con signo) como real con un decimal (dec)
PRINT_REAL proc
    push ax
    push bx
    push dx
    test ax, ax
    jns PR_POS
    mov dl, '-'
    call PRINT_CHAR
    neg ax
PR_POS:
    xor dx, dx
    mov bx, 10
    div bx
    push dx
    call PRINT_UINT
    mov dl, '.'
    call PRINT_CHAR
    pop dx
    add dl, '0'
    call PRINT_CHAR
    pop dx
    pop bx
    pop ax
    ret
PRINT_REAL endp

; READ_INT: lee un entero con signo del teclado (termina con Enter). Resultado en AX
READ_INT proc
    push bx
    push cx
    push dx
    push si
    xor bx, bx
    xor cx, cx
RI_LOOP:
    mov ah, 01h
    int 21h
    cmp al, 0Dh
    je RI_FIN
    cmp al, '-'
    jne RI_DIG
    mov cx, 1
    jmp RI_LOOP
RI_DIG:
    cmp al, '0'
    jb RI_LOOP
    cmp al, '9'
    ja RI_LOOP
    sub al, '0'
    xor ah, ah
    mov si, ax
    mov ax, bx
    mov dx, 10
    mul dx
    add ax, si
    mov bx, ax
    jmp RI_LOOP
RI_FIN:
    mov dl, 0Ah
    call PRINT_CHAR
    mov ax, bx
    test cx, cx
    jz RI_RET
    neg ax
RI_RET:
    pop si
    pop dx
    pop cx
    pop bx
    ret
READ_INT endp

; READ_REAL: lee un real (ej. -12.5) y lo devuelve en AX escalado x10. Solo guarda 1 decimal
READ_REAL proc
    push bx
    push cx
    push dx
    push si
    push di
    xor bx, bx
    xor cx, cx
    xor di, di
RR_LOOP:
    mov ah, 01h
    int 21h
    cmp al, 0Dh
    je RR_FIN
    cmp al, '-'
    jne RR_PTO
    mov cx, 1
    jmp RR_LOOP
RR_PTO:
    cmp al, '.'
    jne RR_DIG
    cmp di, 0
    jne RR_LOOP
    mov di, 1
    jmp RR_LOOP
RR_DIG:
    cmp al, '0'
    jb RR_LOOP
    cmp al, '9'
    ja RR_LOOP
    cmp di, 2
    je RR_LOOP
    sub al, '0'
    xor ah, ah
    mov si, ax
    mov ax, bx
    mov dx, 10
    mul dx
    add ax, si
    mov bx, ax
    cmp di, 1
    jne RR_LOOP
    mov di, 2
    jmp RR_LOOP
RR_FIN:
    mov dl, 0Ah
    call PRINT_CHAR
    mov ax, bx
    cmp di, 2
    je RR_SIGNO
    mov dx, 10
    mul dx
RR_SIGNO:
    test cx, cx
    jz RR_RET
    neg ax
RR_RET:
    pop di
    pop si
    pop dx
    pop cx
    pop bx
    ret
READ_REAL endp

end main
