# Política de seguridad

ManageSecrets guarda contraseñas, así que los reportes de seguridad se toman en serio.

## Cómo reportar una vulnerabilidad

**No abras un issue público.** Repórtala de forma privada desde la pestaña
**Security › Report a vulnerability** de este repositorio (GitHub Private Vulnerability Reporting).

Incluye, si puedes:

- versión o commit afectado;
- pasos para reproducirlo y su impacto (por ejemplo, descifrado sin la contraseña maestra, fuga de secretos en disco o en memoria, evasión del bloqueo);
- una prueba de concepto mínima.

Se intentará responder en un plazo de 7 días y publicar una corrección y un aviso cuando esté lista. Se dará crédito a quien lo reporte, salvo que prefiera el anonimato.

## Versiones con soporte

| Versión | Soporte |
|---|---|
| 0.1.x (rama `main`) | ✅ |

## Alcance

El diseño criptográfico y el modelo de amenazas están en [docs/SEGURIDAD.md](docs/SEGURIDAD.md). Quedan fuera de alcance, por tratarse de limitaciones documentadas:

- malware con privilegios ejecutándose mientras la bóveda está desbloqueada;
- cadenas inmutables de .NET que permanecen en memoria mientras la bóveda está abierta;
- contraseñas maestras débiles elegidas a propósito.
