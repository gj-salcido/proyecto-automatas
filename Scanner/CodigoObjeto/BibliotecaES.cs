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

; ACUM_DIGITO: BX = BX*10 + digito ASCII que esta en AL. CF=1 si el resultado pasa de 32768
ACUM_DIGITO proc
    push dx
    push si
    sub al, '0'
    xor ah, ah
    mov si, ax
    mov ax, bx
    mov dx, 10
    mul dx
    jc AD_FUERA
    add ax, si
    jc AD_FUERA
    cmp ax, 8000h
    ja AD_FUERA
    mov bx, ax
    clc
    jmp AD_FIN
AD_FUERA:
    stc
AD_FIN:
    pop si
    pop dx
    ret
ACUM_DIGITO endp

; READ_INT: lee un entero de -32768 a 32767 (termina con Enter). Resultado en AX
; Si la entrada es invalida muestra un error y la vuelve a pedir
READ_INT proc
    push bx
    push cx
    push dx
    push di
RI_START:
    xor bx, bx              ; acumulador
    xor cx, cx              ; 1 = negativo
    xor di, di              ; 0 = inicio, 1 = signo, 2 = digitos
RI_LOOP:
    mov ah, 01h
    int 21h
    cmp al, 0Dh
    je RI_FIN
    cmp al, '-'
    jne RI_DIG
    cmp di, 0               ; el signo solo va al principio
    jne RI_MALO
    mov cx, 1
    mov di, 1
    jmp RI_LOOP
RI_DIG:
    cmp al, '0'
    jb RI_MALO
    cmp al, '9'
    ja RI_MALO
    mov di, 2
    call ACUM_DIGITO
    jc RI_MALO
    jmp RI_LOOP
RI_FIN:
    cmp di, 2               ; debe haber al menos un digito
    jne RI_ERROR
    cmp bx, 8000h           ; 32768 solo es valido con signo negativo
    jne RI_OK
    test cx, cx
    jz RI_ERROR
RI_OK:
    mov dl, 0Ah
    call PRINT_CHAR
    mov ax, bx
    test cx, cx
    jz RI_RET
    neg ax
    jmp RI_RET
RI_MALO:                    ; descarta el resto de la linea
    mov ah, 01h
    int 21h
    cmp al, 0Dh
    jne RI_MALO
RI_ERROR:
    mov dl, 0Ah
    call PRINT_CHAR
    mov dx, offset err_int
    call PRINT_STR
    call PRINT_NL
    jmp RI_START
RI_RET:
    pop di
    pop dx
    pop cx
    pop bx
    ret
READ_INT endp

; READ_REAL: lee un real de -3276.8 a 3276.7 y lo devuelve en AX escalado x10
; Exige punto y al menos un decimal; los decimales extra se ignoran
READ_REAL proc
    push bx
    push cx
    push dx
    push di
RR_START:
    xor bx, bx              ; acumulador
    xor cx, cx              ; 1 = negativo
    xor di, di              ; 0 = inicio, 1 = signo, 2 = enteros, 3 = punto, 4 = decimal
RR_LOOP:
    mov ah, 01h
    int 21h
    cmp al, 0Dh
    je RR_FIN
    cmp al, '-'
    jne RR_PTO
    cmp di, 0
    jne RR_MALO
    mov cx, 1
    mov di, 1
    jmp RR_LOOP
RR_PTO:
    cmp al, '.'
    jne RR_DIG
    cmp di, 2               ; el punto solo va despues de la parte entera
    jne RR_MALO
    mov di, 3
    jmp RR_LOOP
RR_DIG:
    cmp al, '0'
    jb RR_MALO
    cmp al, '9'
    ja RR_MALO
    cmp di, 4               ; ya se guardo el decimal: se ignora el resto
    je RR_LOOP
    cmp di, 3
    je RR_DECIMAL
    mov di, 2
    jmp RR_SUMA
RR_DECIMAL:
    mov di, 4
RR_SUMA:
    call ACUM_DIGITO
    jc RR_MALO
    jmp RR_LOOP
RR_FIN:
    cmp di, 4
    jne RR_ERROR
    cmp bx, 8000h
    jne RR_OK
    test cx, cx
    jz RR_ERROR
RR_OK:
    mov dl, 0Ah
    call PRINT_CHAR
    mov ax, bx
    test cx, cx
    jz RR_RET
    neg ax
    jmp RR_RET
RR_MALO:
    mov ah, 01h
    int 21h
    cmp al, 0Dh
    jne RR_MALO
RR_ERROR:
    mov dl, 0Ah
    call PRINT_CHAR
    mov dx, offset err_real
    call PRINT_STR
    call PRINT_NL
    jmp RR_START
RR_RET:
    pop di
    pop dx
    pop cx
    pop bx
    ret
READ_REAL endp
";
    }
}
