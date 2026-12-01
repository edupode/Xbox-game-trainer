<div align="center">

# 🎮 Xbox Game Trainer

**Cheats para os jogos que correm no motor VIctory. No jogo, carrega F8.**

*Feito por [edupode](https://github.com/edupode) · [English](README.md)*

[![Descarregar](https://img.shields.io/github/v/release/edupode/Xbox-game-trainer?label=descarregar&style=for-the-badge&color=107c10)](https://github.com/edupode/Xbox-game-trainer/releases/latest)
[![Licença: GPL-3.0 + créditos](https://img.shields.io/badge/licen%C3%A7a-GPL--3.0%20%2B%20cr%C3%A9ditos-5cd65c?style=for-the-badge)](LICENSE)

</div>

---

## Instalar com um clique

1. Tem o **[Julia's Launcher](https://github.com/edupode/cold-project-vi/releases/latest) 0.3.58 ou mais recente** e joga uma vez.
2. Descarrega o **`XboxGameTrainer.exe`** da [última versão](https://github.com/edupode/Xbox-game-trainer/releases/latest) e abre-o.
3. Pronto. Ele encontra o motor, confirma que aceita o trainer, instala-o, procura atualizações e abre o Julia's Launcher.
4. No jogo, carrega **F8**.

> O trainer instala o `victory_cheats.dll` na pasta `mods` do motor. O botão **Desinstalar** da mesma janela tira-o.

## O que tem

| Secção | Cheats |
|---|---|
| **Jogador** | Invencível · munição infinita · stamina infinita · nunca procurado · correr até 2x · curar já · nível de procurado 0-6 · noclip (voar através das paredes) |
| **Armas** | Todas as armas · qualquer arma pelo nome (93) |
| **Veículos** | Qualquer veículo pelo nome (327) · os 8 carros dos cheats do jogo · reparar · endireitar · impulso · sem danos |
| **Teleporte** | Para o ponto marcado no mapa · 10 m em frente · gravar sítios e voltar a eles |
| **Mundo** | Hora do dia · parar o tempo · qualquer tempo (meteorologia) · câmara lenta · **densidade de pessoas e trânsito** (menos = mais FPS) |
| **Caos** | Armar toda a gente · motim · todos contra ti · atirar carros ou pessoas ao ar · limpar a zona |
| **Memória** | Procurar um valor na memória do jogo, guardá-lo, mudá-lo, congelá-lo · valores com nome do `cheats.txt` |

Teclas: **Cima/Baixo** escolhe, **Enter** faz, **Esquerda/Direita** muda um valor, **letras** saltam nas listas, **Page Up/Down** de dez em dez, **Esc** ou **F8** fecha.

## Para quem quer construir em cima disto

O trainer é uma DLL de mod para a **API de mods versão 2** do motor VIctory (`victory_mod_init`). O código está em
[`crates/victory-cheats`](https://github.com/edupode/cold-project-vi/tree/edupode/crates/victory-cheats), no repositório
do Julia's Launcher, e a API em
[`crates/victory-mod-api`](https://github.com/edupode/cold-project-vi/tree/edupode/crates/victory-mod-api).
O código do launcher está em [`launcher/`](launcher): `launcher\build.cmd <victory_cheats.dll>` compila-o com o
compilador de C# que vem com o Windows.

## ❤️ Créditos: mantém-nos, por favor

Isto é trabalho do **edupode**. Podes usar, mudar e partilhar segundo a [licença](LICENSE),
**desde que dês os créditos ao edupode e ponhas o link deste repositório** onde o usares (README, notas da versão,
página do mod, descrição do vídeo):

```
Xbox Game Trainer by edupode — https://github.com/edupode/Xbox-game-trainer
```

Também assenta no trabalho de outras pessoas, creditadas em [CREDITS.md](CREDITS.md): o mapa das funções do jogo do
VIper (contribuição Whiplash, LGPL), a tabela de nativas do rage.tools, a NativeDB do ScriptHook VI (CC BY 4.0) e o motor VIctory.

## Bom saber

- Só para um jogador, na tua própria cópia do jogo.
- Alguns cheats ainda estão em teste (marcados "being tested" no menu). Se algo correr mal, abre uma [issue](https://github.com/edupode/Xbox-game-trainer/issues) a dizer o que fizeste.
- Os antivírus às vezes desconfiam de trainers, porque mudam a memória de um jogo. O código está todo aqui e no repositório do motor.
