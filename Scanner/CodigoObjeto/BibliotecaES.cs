namespace NanoRBCompiler.CodigoObjeto
{
    /// <summary>
    /// Rutinas de entrada/salida en ensamblador 8086 (INT 21h de DOS) que se agregan al final de cada .asm.
    /// Convención de registros (Fase 6, Ejercicio 2):
    ///   AX = valor a imprimir / valor leído      DX = offset de cadena (PRINT_STR)
    ///   BX, CX, DX, SI, DI se preservan con PUSH/POP dentro de cada rutina.
    /// Valores: whole = entero con signo de 16 bits; dec = entero con signo ESCALADO x10 (3.5 se guarda como 35).
    /// </summary>
    public static class BibliotecaES
    {
        public const string Codigo = @"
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
";
    }
}
