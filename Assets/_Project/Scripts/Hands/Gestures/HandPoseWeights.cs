namespace CardboardXR.Hands
{
    // Made by Tools/train_hand_pose.py from HaGRIDv2 (https://github.com/hukenovs/hagrid) and made-up hands. Unlike the rest of the app, these numbers
    // are under that dataset's licence, a variant of CC BY-SA 4.0: see THIRD_PARTY_NOTICES.md.
    public static class HandPoseWeights
    {
        // Each layer's weights, input by input, and then its biases, as 16-bit floats.
        public const string k_Layers =
            "AAAAgAAAAIAAAACAAAAAAAAAAAAAAACAAIAAgAAAAIAAgACAAIAAgACAAAAAAACAAAAAAACAAIAAgACAAAAAAAAAAAAAAAAAAAAAgACAAIAAgAAAAAAAAACA" +
            "AIAAgAAAAIAAgACAAAAAgAAAAAAAgACAAAAAgAAAAIAAAAAAAAAAgACAAAAAAACAAIAAAACAAAAAgAAAAAAAAACAAIAAAAAAAIAAgAAAAAAAgACAAAAAgAAA" +
            "AIAAgACAAIAAAAAAAAAAgACAAIAAAACAAAAAgAAAAIAAgACAAIAAgACAAAAAAACAAAAAgAAAAAAAAAAAAAAAgACAAAAAgAAAAIAAgAAAAIAAgAAAAAAAgACA" +
            "AIAAgAAAAIAAgACAAAAAgAAAAAAAAAAAAIAAgACAAAAAAACAAAAAAACAAAAAAACAAAAAAACAAIAAgACAAIAAgACAAAAAAAAAAAAAgACAAAAAAAAAAIAAgAAA" +
            "AIAAAAAAAAAAAACAAAAAAAAAAIAAgACADbL4tgS4JzUvKKi2QzZ0Nw8+ArSuNWW6NqvuuBi6E7TGLuM2YbKBNs20T7SFuJ60dKrVKT4r2bGwOpg5V7kVuQc6" +
            "1DPlvscvN7eiNEo8LTNHo2o1j7z9LuCx6y1HssW0pjHrNUC54Lj/MFM11akkt9awTDOFt3IyYrtDN/gzDbbGrBQwaqigrji2giyKLmw60zSlOOmzZjVLuqEq" +
            "1iwktYYzUrClM6wuHbBmrDa2kaxhth+6nLyBKgK9SycyMvauUTcwuk6tkSmZuZ43I6XIOBGuiKaur8A2/DgAMmwti7DGsQK0UzDRL82w+C85rzS1NDsitcuz" +
            "TzQbtWsz7rEGMtKvK65SuVqxPrKgM08vIywlqAouDag8OJolXTvXtPCpjinqNyayNS1dNGaxtyX4tUkyGTezPFi2TzB4uOS5qLZWrWuv66S2LSYhhLWUuVC5" +
            "KThCNgusCLmRscQtfzKMNdC3FDRNqxi05jjPqt8sIbHUNzc3QrUQM4oyEDQlMEiv7awWMX88W7O8MImu3LWms2u5ojaZt320QIstss+zeq7cs9s1aKySn7Gt" +
            "yKi/MrS2+rWpMruyFzL+MTa1DC+MuHo11LAPKGE4IzaSKR0wTzT/MOsw4bDRseUmO6aoMME1kLQBO52vDrOKt36uzjbPuuGuizXmsT2057tCNx66Ia8qMsmr" +
            "RrRKKrYxRqm3mgCrqhMGqxA68bQaMpM0RjthNvss+jl7vpu1yCCnqiOzpDCvuMaqcrSONF44rio+Nq4spje1ufa0+C7lsOc5qbWQKOkpIbSpryoxcZv9Lp0x" +
            "RzG8s1QwwbMcMCWxlyzAsoG4ET1LMn0tEg7bOEksTzPVMcq4QbSctcshHTJlLrsz+zr9MMKzA7JksWstHTiUtc6tk65oNF0oezJDOTWvgaUsr7k0mjpat6iu" +
            "nipTuVGw7bYOsLe4TTRPsfYyUzXZuYi4u7ciMaSmNLWsrY4nbCpBMG6zuzUuqL41zTYvrGWlAa/1L9k5bLThM7IuLik6rVy09rDpN2e4figUunY7bq19OFs0" +
            "bK2ToMY4cTGsOVI44jg0GuYz2zcStcwxJroRqyQyabpysFezKbVbuBm5PTGpshC4PLejOOg5ey4fLjG9PrXvuna2orVrMcsybjkFNrM2yDpWOP80dDiMOlsy" +
            "dKk9PzY28Ln7tOU50zIDvJcwWzjXKxO6P62zs/01QjDUqGS2XZ75McExyDfQOEMkNTpEtvO1gKhGsYS0pKgwLVqpqLhJKlU6DDrNucY1NjRNp5Ow+y7auCUm" +
            "8SOlONS5fjBst5quE64RN0m5brH+szszpbgRtF012C5ut8ky4jEqOPKqQbgoMpw4QDeVLnotw7tnNqW0bLbdMaAptS4gsaeq8S0mt3k2kK+jLvy4gLZMMWi0" +
            "LLoWtkCw8DgmNcuu1KtnOYa5srvVM2e18azoPCMyhLB/LY649bCqsdKprbIfuJ44lLietg6k+DAxNnO0Zjw0rYCyZpfVMeAxALmtuiWzACo5qGOxPzYGubCw" +
            "WrLYMQI0yCvIr1G4yjmHuLW0pLInumQ0UTi4MfCxZ7M3PskzsLVIqCswmrZTNbYye7J9OBO8PDpzur80Iq3BsCg6FimMskk6Rrm2OZYwzLNOLtm6GjaDOSsz" +
            "+7AStos5sKuRtAy2E7b7uIe2MjVGvP+4l77augM22zRXNtu0OC4cN00sajgeqyo66y7+MPir/KmkpOgwnry6OQw6dLRYua+6nbmDKBEyA7EvOvaw/SoVNLGk" +
            "njz0OgO4uzvNNQo9gLB4sx8y8rfsMO4w7TQBOma1JTmGqy8fODXbNnssXzHorYC4EDZyMuM2c6usMhG6u7W7OFutgrepNAs6UTXfsrGv4ziwqnc6SznfM1c2" +
            "pbE7sJ24Fze2NxKzGi1fsW+vhLx7sPk42jjGsUk9pLExtNE8KDTHtv64Ayr1vSs1yC16tzYwpDZErhQsAjO0Kt+sibLrrK40xrrksuG75TgwuZEtDzB+uMs4" +
            "6Srxroeupb0XsmwtNrTOtZ2wkDJrNHWi3zWIJncsADmotIctIbwgsOW1O617M5mzFDeeJ4Ww2jXWM7s4y606tHcvkqU4s+kvb6mQoxylALDmNFypd7UQNT0w" +
            "f7dZOVg0/Di9u521TrPCMvKsAbH3Iz2r9TJYugYw7iBZs9O1nTQBNOMxC7V+OG+xa7IMMmK1Wi85MJIywLk1oCm3XqtVNMMwL7GWrlUmBa1+pJU1XTAfMQOu" +
            "8yAGthk86KmUvDaVVLV/sxQ3Hyx/tSqweLXRuh45E7YpOX+4dzRROLIpviyhNZ4vibiDtRS2ZrtypgqyILIhtlkpoDQRL4ayxyddLLyf965PsbUzkDRPsjm1" +
            "PbYGMeCu8bWoN4QtdbSKNTwusioLpv0tFiyfNYmnTTRGq9gtgJyAuJUxyC4WOXUkyTBOsi2tdTWkt5Iw8ywANS04hjXiNKa2ETcdJws3rjitsLk1W7J0sPmz" +
            "YToFOi25izC8svoq/y/NNNItbzN3MXK2rbQJNYM0Kzr8OHGyaDLJNXqks6kSNZ2vGjhds6kzl7bRtDumorpZrdekprZhLKwxXihVtMKzMayQuN+5UbADuYi1" +
            "Oayur4Ghgi2Dsnc1N7HFNpgzCjJTKDY40a20nGavcDTjt6e0/Dhkt8M29LYntgcuXbbYOLQ2abcUrfqrTTHXNCgzBTUoNoWvLrFuMJa6yDUyME2vmjAarEU5" +
            "cLdOtf+2pDb/Nzkxkqw+MZyt/jBuM/qxUrTksck6ny77N6Q1fSrvMl+0BB2bLMa0PriitA0vmTGyN9y7wSqTMk4y4rJ0pkorBLOhruA0J7RlpEavW7T7Kpg5" +
            "dTRyLqEsqbIGNVO29DcKrx01szTPslEy/i7nMgsugK7pMEYxZLcqLaU50DO/MAmxgzbdqzOkCrdrLW+rITgROHutWTQQu1qzBrKXLBqsWjLJqqKzQDNlKws2" +
            "mrWJIvMwTbZoqCGu6LDwtp4xZLh7pkwjNCj4NiGvTTOoORMpZy0CtWatbbVgLdCiSzELsOIrPDh7NN+mlTYjNEO5AS/KLpGyIy5LtAEwpLhstp803CwcNVCg" +
            "Ii1YNAQqX7apr62w86kRvOu5Cik+tu2rirdXtP+xBDHEtUo4HjF+MvGqPSXprCk3dTXSr1ygbrItsQusIjgGtL45F7GsttQfJ7LXOdmfPbJII42gwCVytO2w" +
            "8DE5qAEsJzjyqNC3nq5hNGiseDTkq+E1wrNpt9OruDNeONWrBCyqNVYYWrGTsn22M623KrGsoy4eOC8zyDJVNr009asFNL4uvrmNLiqxbZ7xKK+0YLFAsLOy" +
            "37TPMqYvhTCONNgxmTENHC03TbRvMHAwPLcLrVk1pjIQLc+0JjTdNNU1xaxStfE4KS0GJb63mDNStCS3GrNHtbc0TRlIMamu0RgWKfkxxbtisyosQjXbNAcu" +
            "jjXSuGGparWqMxKx8ypatBmvjrNQrZ8yirT/JEqy1rQ9r/Kzz7LNLPysyLfvNwAyVLDBNl+02TaqNVU0sTN/qGqtrrYRNAkxzbQTsKgx061/sEEtTjQ7tGS3" +
            "PDO0LesyObi3Jf0wVKtpuQ42GD2pskq0sDU0t+escbaaHDw3QLAlulE4762OtrE4VrkWMkew9zlkreEx1Cw7rMcxYbRItw8yhTZXMPgpc7MQKEE3RS2xrcY5" +
            "r57SqF4f1TiIria2ozGtokgUcbEItI21e7LDs7o37zzZsXE5ark+M0Kx1jyIJ7S5IjiHq5UuczADMr6ovqlzOJ2wDxzluae5dS2kM0m80qe1LoGwAbfDtvM4" +
            "ASxCrXk0d6smMPw0LLUltgc32bT4tQS5dKwGtSyqejJdsii0bTXLKWCw6jNyOb62dK0iMXuxyDjdrx84PjKmrVs5AC0Mtts3L7GFvEO4QSdSMDqy+Kjyp7Ib" +
            "sSI+NRE4+riaMnc0LrZVMYUsgJ0qr+I1zzVYOtQsK7QZKbEyTbeqNI22Tq7qKeC4py9SsJmxkasmMTgzQjgLMN6umjg7O0Ex8zMKtSGwujR/tmY4ebN2N3sz" +
            "y7j6LAkzZrgOMEizYri4rDiqe7ACt28ic7N5swgtt7oPscu4BIAEAAcAAQACAAkACAABgAUACQACAAIABQACgAIABwAFgAcAAAAHAAAAAQANgAQADgABgAmA" +
            "AoAFgAkABQAIgAQAAIALgAGACAACgBYAAoACgAKABYADAAWABQAEgAOAAQAAgAoAB4ACAAWADAAMgAmABgAEgAQAAwABgAGAAIAAAAIABQAEgA2ADAACgAWA" +
            "AQAMgAIAAAAGgAMAA4AFAAEAA4AJgAMABYACgAYAA4AIAAEAAQAHAAyABwAKgAaAta6PLx+0XKiaqIEwr7i+qm6o9rP5tp2wkDn2K7a0bzCYrJquoixQs5Ez" +
            "bTCCMgIrqiw1LGSsbLdKojwxEbJJNauyOTR2rLWpyqk+M9elHjRwnrIpHLhQub0gAzLEN2KNjDTZs6ivvzSos38udyUhrFE0KzDklC6vUSieMEY1VzROrDU1" +
            "9Kh1pZi3bTg6Mqa2faM1ue4rBDatLtIoYylSMK0sqRsSpuwv1zLNrOS0HLDaM+QYHqzLNX4yWTDGtrU1x6wAMiWzf7BTMjU0P6ojtdCvxLkGsfCvaam3KcQp" +
            "a7IvOX+3kDy0NGKmwzQxtJQptDFrMd4v8K75NwUyILQzpNit+TIdNKUuvbbPsY2mA6w+OVm6jLWCpl64CLefMFA36atoOHQyOrUpqXYm5bFTL2suP6oVrdGy" +
            "0DSuJtU2MrV6OlMyVCo/tAA4NJwStIqu8DWPskAqJbf1NKE07bIZOca0Hi8uNFW5lKF8r7W3R6bOrhAoTCinKpWsnbIEM6s26SMYqm8rPbZvskA0jrGxMXku" +
            "Jyo5Mf4z5Sk1KLO0/rE1NMy02Lj0rT+wxTT+NJE0rhSAMzMz3jOOErY0OrNALp6v4CkNLnGxy639OWKokK0RsNS3+zHgMXgzOTNHtjw65LSFKCW0V6oRsset" +
            "K6rrrYgvkax8L0GoIjJJLjKxO68BrCE0HzSUsNag+LeeqtQm6DIzNE2zMikUpnuyHqaKJP6sgjQStF+yt6LGNhCwxjRvNCk5FK22M7OudC8rrla4t7CFMjUq" +
            "5i09LOaqHC7aqTkxELDSp2+fChzWqgikcylYObG3fzziNLorTDAVsVQxoi7fmr4tKTVMMoYz5i7jtDyvMTV7KMWlELiYrPYrgy0EOPy4srBrL/GtIK02Mus0" +
            "ljC0Mrg0rrA+sXGu7qxuL8gtBS7oMkOpii58I5U4R7bEOCszRK4It5W0lqQmsOewpTECsYOtMrIKNtWw4a82Nk6y/C4uM2eyiy1FjSA04zDEKnKuzrKJrTEu" +
            "RrJbr88yaywwNF6tiCplKVKwmDLsMHgzQDV9sxIzu7SWJoGvUDB+MIMkxrjKNCI0STi3NCmsyzL/NLC0+LR3M3Q2/Sx1snMxqrSssk6zhrU/sbUcFKslq4W0" +
            "/K+/sfEq3jAJsWAxjK7ZNcufk7F0qqMycytnMxI11KXcNessXDAhrT20wbJJN+0zEbS5Ly41fbixsGA2XCsgJWyu0CXUqfEwjiYPrNK0liitJfuyV7QzMuo2" +
            "F6oKMeApsyI4EJ4k1TRsONIuQjGTsUE5NbW9lCGwHDFTMn8vnzDKL6QpxjDAJA+xzyxQNz0y1zTfsKMvYi9TMGG0Ti3frZuwL7W/sRIx6THHry6xuK18scYx" +
            "qxrHtGmkyy0pKq209DFjqc8uGzM0sKuzDLQGNUAoz59ZLoujszL7rFQvjauMMAqxRiLrhUwwWrPPsQMxyi5qoZi6fqAfr9Gsx66Rq0u19DmLMVa0CzD+s+Ix" +
            "lrXctVo41KZEI6w4IjQLLJwomjHLst2rFC9GtGWzdydGK/wusqsrsg60IqYWshssDKwVsuQppbmSqzYxVLh4NpuunLRlqCatGrA3sjS18aobqpS1AjIXt/q3" +
            "5yi7KYwshjFitmc0Szbxu14gcqvWJb8zCCzqn94pa7BiNUS4qCBQtMGwYTUcr/gmm63osB8tvjRXs048zrAFqR0xAzUyNuwvRDjns7mvwjhaMpoxXKmEsMUx" +
            "FbS4LRMyPyXstE25PC5EssOz8SwlNccqd7Vppaay2C9ksrKtdSkILO0zUzw8NKCpjTd4MgwxpK+aqp+73zJRrPs1qa50Nag4wTh5OOOsa7Flse2wJzOSNm04" +
            "VjICM4WsFzFzsN22AbT/GISxVa1pOZ62Z6oDKbWvZDTutA6lfDkks8K2KzFNKAWwIzCZsq4olLGHpocs/yrgsLInAqXprbSvzrMBL724HThrtLmqUCF7KCc7" +
            "m6c2s0+yOq0iH2E0Za/ntGU276nFtxixpLfQNeYsZCuCMO+4h7FVMgsy47HDNEo1ISZ3LC2vuanCIDOxfDV4Ineu7LDzsny1I7WDsSG0BzqEos2tXSgbn5uv" +
            "hCn7stuyAah7NAwUHjAgsZet5SyzpK8yDzCwNaqzkjM4rJGz2bAzJGmvczWZMEun6bNqtyE1EzOMOKurGjVrqVwxqypzsvSt6yabo4IoqLRAtS4jaiy6MpKX" +
            "57AWL9M0uK6ILAG0CznLs8+sK6O1to4yijRHrXAc/DFtMRIxCLO/JsIruzUlLJO3Vq6gNJY0FK2jMZesGKoKuOssXarjMF6hHLDdNYUxKK+Sue02DbsztQmx" +
            "NLJspfW24S1CODu2OrFjNrMxHTNWGkqrWDTBrIinEDIVr1ayR7ErrICzCSaWOM4voq+qOAq00yEKsKQ8pLcGNXey0rezLS41SaqTKKopVrGMMGQttqu1KxEs" +
            "OjX8sHgsCzeXKwM1BbRvudGsHSlqtKk6gjOmqaUzADd/saQtcrUJBVmvorPRN5SukjYbts24C670rGW4CazoJ66m8zE4s/Gy2KHXM4w4fitfq2ix2ajBsaw0" +
            "hCSlN90vpjD1p/6yVjUmLMSwsTUWtlA0nzSyNDQwrilYNsarATS2L5YwPbSgMcWzoy//syKyAK0Fs/axZzBlt/ItVzS9rxw32SgQOD00DrSpuKQ2HLScq3Cv" +
            "FLGqMR2z9qVisoosvbRponcyfI0XqEy03q9MLRIdPLQvt3aqCrhKMbg2QCs5KUEorLJ0rlcwYqwfqkmisjRpNg80vJRWLA6zcbM5MGI0Qa73NnEf/7COtyqt" +
            "T7GBNcejEjCfNOcofjBTs1U0m5tXsimt+xo0q9ywfZB2OLWy3LRwNDcz97KxqUEcWK45s7AwAS+0Kle0GyRZspOxxp1mLx+vFLjyOJQibrDgta89l7YJNMcs" +
            "TKhRpGilGq3WtOQzcDSWrg2t3ahZLCkwLyzMtT4x2rIqn94xsbRvuAIzBSb4uO6zjzL5rBIwVDASqyEv1KXknHKxny6BLFSuWTk2HYmz8qafrU81+azAMb20" +
            "SbL8simpdzIysZCiA64DMP6qgazULGA02q0vMTEsGjVjsyM0tbUTrDicJDKZtUwkKDCAN3awRyusraC0XC4VNIspCLZirLcteitGsFiy0C2UsBy0rjQwoU+v" +
            "x6XKsAA1+KqkMl2lDTT4tjsyHirjsEa0SKnXr6Uz0ixbscg0bLSQMdeqOS9VLKKmI7RTM0aqlS7Fucgtirl8tHcolax6KC0vcioXsE802S/+L7k0+6pNMMy0" +
            "MLAtsds4nS4IM7ApfSUOJcUwJLDlOIGwAypqKoUnW7AGsMeoYDKCNs0sYzUbM7CuQzTspb+uyLMBL+E4fSjStXaqvqadpC+09K/cKgW0wLivND0uAzGQqGcv" +
            "C6iYtYeqW687uFEsPzGjLHQ1tKG9slUwLC3OrMGyCrTWmoQqODTrsX6wEiX1qZ6kci+tKJipY7eprI6nIrOZrtmvK7CusDG5ELP0qO4qZ668LF2rUzaINH6w" +
            "P60Vs8gwmrZctMQ46iP8seg5ODjvrHimY6q2q0S0s6sSuLm3OqEBNBEyGDIssE8p3yuVtYm1VjOguEmtVbUXrXIxpjQVKzSxaChDtmesQKn/scewV7IhsJIi" +
            "XDagtYqyEq/ErDUztDNJMU83dzh2N9unnTDNL2C037SDr2i5ZawlOD+4Rq7WH6wocS+zLTkw4KM5Ll00bjaiNH+0OTHTpEwwXjCFMKe1YzTIu5OqmTYkNHaw" +
            "LzIYLmw0C7GvMjC2jrb9rqg6JaQeLkq1VSydNpkszK0isNY06Bmjtnaw1bP9Npc00jBkunQ4vzpINXS0ELmLKlmyw6xBIeA2KbATNAYrbC4kMaI0k6Frs18v" +
            "jDR8Nm+ygzkjNNUrMrXkueWmCzdVsUutE7SJMdmuyrQEsEiwp6boseoqoTnDLC0wiyGWKNCyk6a9soi1ajfJNoQuMjXIsAEux7nLNwYshDqbrs21JzkAt0uw" +
            "3DX6IFY7yayOOKSw7LWSNeqwlLf2q1c6lDEmrBw3cLPYL38xYSYVNmu7WK2wL0AioDhVN8KxkbXUMi6y5rE5tZQqoTOcLJ04hi6MsHoxUa2XtMS1vTm/sBQz" +
            "lLUfqJgzZKSusNcxNra1rLo1SjHnM1M4RjSktmCysDVQMN+vIK+NKXOzOqrYtV+ribHVKbmoLTFktp2vOLWRORGv0jeiMYM1mLYrMGW0Wq7xM+e4PTTXrden" +
            "Hp/aMbokgrJSOBEqWDI0NIy10zeosiA2EK0frNawqKxmtPaw/jUCovI1hy3Sqho2ci/QtFS5EbDcKXawlC+VL2OsBbXjuAmwA7luszs1CyerMQaglrerppQ5" +
            "5LiJtSswrKs8sNezqa5Cueovj7ZTMlEzF7Ibrlq66SqxsMMs7i/DsQq41TFHrkGyZrZEMm+0EDisMxSxKrLINVO3mrUlKvCqdLIQKzA4XbawsD2tsi6rLlY2" +
            "BiJULvGtgbArqxIt5DTBrMIyPS7bNc6w5bPkNz03Ky45LZIoNzUaMR4w+LYvtacwLyZuOE8stDmMraO5d67/L5y5UjZ1qTYyXzNYtQuzy6LWN1A4UDBtqWSp" +
            "3CSUMSgxNzkSIfUusLEYrCuwtS7/pkixP7BkL+Q0u7FKOCmxwbYgOMAoOThmNCI2/LCNMeKy4Ta4tnSw56wiqjSzt7RhsxIqcrUqtdykDDTNMRYyGJbfuIUz" +
            "Vi/uHYCx+rOBMMaxeifOrTm2hTZ9KaGvPLZmrruv4bKfIwCg+ylONgys17b1tMg51isnNvazHCwyNuqzJTBqrwcTuy7/qHYxHip8CBmwyrYvMc8tVKs3Le8y" +
            "j7YQt2ct+rXDMDwuCa2qIkYyyqz0N8w4na6lqtesN7J7rEgvTiweuzYv1rQWLhWo+rilsO20Tq7KtCEz8S2Epym4+TPnL/2coSwfJZ8n+zYYMmssY7JEo0u4" +
            "7rS5rasxODAZKQ0z0q+Yt9UujinRsgKtS695r4Cu5Cpgr980dbXuLPUyIqtTOTS15bE5NVO2cS1LsHAfFyy6L8EoeDU+tEewaKkHL2KybziKMQC3CJ/SrIA0" +
            "gDMOLiG0XbNqtt2x+jVOp6ky7LRVrsCqsrNHMcgwyTTVMMCwTSp9LkK0R7gIkzw2qTURr6Wyg63GNLyza7BAMjywcLAfLbOtj6xuMQkt1TR2s0qyUbRMMjmx" +
            "zrXHMb0soxbaLLOrxS+MNEYxmqyOs08trDEVMu20a7bvLvsv1a4cspexJaz4NWquASvVs+6uWrHquGks5CyHM9c2KLprN04qAiwPM5Gxi7KCJPwy9azBLEK0" +
            "Za1BqXAyhrC/tzYyBDKXsfyxyixCtU0vKjZIpLqt76glNNIwIrIgudemZzYkOgGtXjjtMaS1pTDaLBWwybHHum45zi1Ps8uzyKhDrEGwa7WXtIavEbUeNEWy" +
            "SqtHODAxPTXvsp6nozHQtk0qjC46rhi2bTOGoLIyLi+Yq9m2oLTDuPWxkjHeMOquWCmrKd4pPjeOti2xHLt9JTS3ArL/MU60CS5GMXC5kK0SLNMvgK3PIZMx" +
            "kTmsNPu2giiDtEsvSbRduUo2OifcpXo5oTjNKhIxcbFmsCq25TH0soMqczKaNY0sRjLetqqw87aGrZWlxZ1tNuU1BLUjMcoyiraTsM6q/zVguI+n+LQfuIW0" +
            "yLajtjUsUzCANYaqbBtRs3IwD6S3NAyuFi5INP4uPjM7OSioi7RkreywT7WPNnm0r6OzrRKsVSirNUqzOCw1NM6wqqmwMfSxzDNCqaM2GzNnulEyajRTN5cs" +
            "gDXGpjK32p2lshQwSrUCtPKoNrB4r+q2G60rsxc2HDOSs44w9C3NuJ2wnLCEuAaxzzz4NuYwy7H8MAGeebQvqJ2nIq+errWvbLSFNaKxOTiaspsuXq2RtPe1" +
            "Li3iseuqLbVgsji0d66wMkI3b7gdspmtrDXAMT634bSxt2C2PrGTtIGuZjk4sRwnBrSuqJi2fDDNKRG3ki0PL7AtnTG7L+w0ALHrrvgstDOJscAsQ7R4sPGs" +
            "Gqf/JBe1drTfLuy3IC1Js7mtD609rniy2rNEL+2sEzbyJRuxSCYZqxUqzS75qhGwOTIPLYOpg7YGsBGxY7Vhqu2kKLixraG1x7BWK8i0pKo0olyla65FtS44" +
            "mrBHNMkx4LQwsgW0AADjMp6xSiart70wDS8/LIas5ixGK/eYbShlLcy3zzH0It8pty6ruVi0ZjIZrv2vIbalOBywU7CJNIo0nDI3Jyos+yn4tDk0eKqNKFYw" +
            "0rFzN2kycydBs8+zs7G5sfq0AACHMxi1mTJ5NGi24paNKsI0yp5ZslK0r6zSNEAudSbLNWEu6S0ItdGsmzHiNZAwRR2oIkM17jLCKiu4JylMNkStsTP/M9qx" +
            "SLbLLUIz/reyMH8pDDhGrPwgETEArMSoAAAQNbm0ryidsXk0wzTeMa05+7XlnHWyG7Kjtz8zhbE+NMOuzCQ1r9a34Bt9t62t47CxsDAxvLAPLGqw3K8esLUx" +
            "Mra5Mny3MJ3Qt6snt7gAqbitUCpysMC14rQ8NeW2AAAZs+YzDbc+sXq4OrSXNIYtZrASKWyywLCpslYtMLZwMxkwtCxVptYu47iFsjK8ujbLKBygrDNEqdEu" +
            "winUtVA0PLZfMOQsaqbYNTI1SzAGtZivZLPuuEU4YatLriK0AACvM1ctvTQ4NoK4CKTbso00kCwGsqUunacYtCewLbUZKN+1ui72KeofJq1ENoUzLzQzM2uv" +
            "CS4+KQ0nojX+KjgssrH5quA3yhk8txImrS1kNAYpga2JtHgxRCNCsgIWAAC1NEc1fSo2suag6bYsrC+q/CMmJ6Ks5K8+KM40dKkWoEko/7NYtH2wrzcQp3ou" +
            "9SmXMkwuKjTgLmUyybQCtwuwnK9kNrizPLTZHUG57jbztSO4D7Nvs7OgQC5NJgA2AIB4MRizp7rdL3suvTLDOBiyNTb6rDAuOKnQMkOxFjUdMEQvDra/sDey" +
            "TSsZsAmzwS0ioFAk7rQALE+1xDAgNOQ1ATA9t8K0xLCRtEGzBqLhtAe0yrZOt7c0yCsGq/o1AIBethAxzDR/txUpd69Btaw156IPM/owLzDiuAK1vTOUrJSw" +
            "fDhzrPGRoLD6Ml432qkVNEIumzBwsyEz3rNDrdG1X7Zup22ySjGCsvW4UTaKLjUt/qh7NqAuNzEhs5YtAAAcsxwvM7FxNMwjQ7TwJN2mVTBgIbsse7JNMISx" +
            "hrA9sJ8yILSCstKoXjf4tQ401i4jnXihVS9lJUow0Cy9sPCxQTR0sVoiYrQNMnU4rjM2uCWzlribMfWqVTH3q2owAID/sIGi2LOCNiG11TVcqKSwiqzXND2z" +
            "ozNgtX6oQRqKK8svq7apqySvG60qK4wuAasfp2+09qzNqNcyGhEKpEGkWS6SJOsydzU8qOawFTBtqe+3sLDpNguycLWotDmwAIB4Lj+v7DMvLz4wrCVwM26l" +
            "gTI6Mgu2PTJKNLsorKylNhE0lKtsuLg0dKgcL1QyezSLIt+tQKvPthMyW6NzpK62zqr1Nio0cK5RtgEtCbOaNziu7je9M0gydyuTrDKxAID3LKUsPSWbtF43" +
            "J6sttCsvkzFgsDKiiDI7L5UyWDAcqD44vbVRtF61lziOsE2tIzg5MAg3S7U8LzE12bIpMZ63kLR+KIqw+7IasZe1ASwRsNMygCiBKMc3ojURubyrAIDJNnO3" +
            "GLDwKnSxhC2TpaGylTaSq3A2tSJ5rRgvL7i9slK5ijT6MhioYivUpiy2E7CgIkgrsbPls3U4Ey1YtCwvvKUTNmg0prHFrhUy2zWusEivAa12rIwvvjfgIgaz" +
            "AAC8sMU41TATqwY0HzcxNj641jJbKYMsGjhAtXM2aLTgvrY1CyFTNkkq3CPOtOylgbiouPaqjDV9NZaif7DNsrOkkjeStl4y5Z1XrpmxQbTCNBK0OLSVrEM1" +
            "bzHnMNO1AABgsm2wyrERtQM7T64GK+suialUIDAuyLdYLl00QrPCLUcw9bNlNPG3cDSLMfutSDLQryw2fqjFtFMpzC3QMhYbo5vUrZcyVa+DtOQwnzD7rzIw" +
            "tyqusVeyDi9is4otAAA8MhapgjHwI2ir47AiLK+w9CyHtKYzijS1LISwurLJtJkuYrPht+Ku+KU+qMsyOzP4LU+0n7Z/NCcwiy8NuEk4ZyymtoqveC83LT4y" +
            "bLQUN3mygbUwJ6Gwn7KFODs1AACduIa1H6h+rGA1M6wCs9c11JSPIvu3OLJXI+65PxjUtGg13jSBtrk07i50M30tOTNStXQrB7hSMWe5C68StqMwUbiTsAC0" +
            "ozVkMi8t9bA9HWomlCsqMieq/S3lpCW1AIDULswsqzFqLtC3BhsFNH4tPiGzrhW2RDanMLy4sKzxsFWxSLQSLXYpTLrFJT81HjGjrUSzcLFfKc2lizWat5k1" +
            "o7GjsPu0a7Jks30wp7KmLw21uzV9tkOw/bX1Osy0AAAouTczyrOEtV4yWSjzsT6waLgYMVKv7Kn2t/awLjcPN080RrwJtK8wtqQCsFyym7BAto8xiLlBnUE0" +
            "hqydMEasSq5qL6MzgTDULom1EjZSrw22WrBZq0Q0XLKqs5Q2AABtNEsy2zBANUiruS6OL7u3ybNfMeOvOqw+tN+u8bjAMigqfbMitGOwqDHVog+zdbIKNYks" +
            "YjFCMtA1haevMXCw1DTItAU2QqxHKyotyzOBMcSvgDafNLqyrbWXrGA0AAAtLgav76xgNYCyZLkKNHYsd651soIxLis8N9MwIzDbtKCtDrDMMmevN7CmNT6p" +
            "YqxBMU0wRaqRL+Klf7cNswGwBDJ5tDMubRhmNBGssiwts54yfjJeLGi1y7XuI6suAABpqt2w1jN9Hgk1xSVvLRe4JzZlqmQzZ7BlL040PzYIM0817jWsMjm0" +
            "FrDBMbWpU6kusi6wI7CQNBKrtC5ItA20Tql6MYO1li4lNFcxVDiDMBMqRzbItzo6RDAuMDQxAACdoKO1LS+bsJ8neDeCqfEl463lOJYx9jKiMiUyr7C8Mb8z" +
            "1y0Zqco2JCjosIiwSRCKN4a2EK3SLW43MC2MugS1QLPktSWtL7g/tRq27DVlMSKxKbT1roq2j7OysQe2AID+tBQhNra5MNIwdq9Zr9e4kK83MCm3mbZTNEm3" +
            "17Rzti60NLlSLJ2uW7TKNa4uULRXtf6ocbWSp0+xDbVssaI0STXYK3w3AjTsNsYlJq5HsEewH7YhuSIzijFMNcoxAAAVL/M5wbBlNVItDbiDrNW1f7DjMroz" +
            "NC9zMAo2Zrb+N3Euf7QdNFWs5R4Eroq4jaKCJRS1by+HrcEqmrFkud2yvyl2L6+5NrYeqh+06zG3KZc2NbQJNTgzYLDErj6vAABCo/Ovxin2r5WvWThqqm8m" +
            "2DWrKhE0dbUNLzq18Yh4NYKmALRBtkAzHjVkoAouQbQpNJ82k7L4FqCq5LFdsWgszxtdMP2xBjOrLE00ETUms/eujLJDMHg0khTmNNM0AIAUrnC44i8PqSgk" +
            "DTkptCuteLF6NFK2ZSL6NUUoXLBeON808bEoMdY2AZipMQmjhTTItJenDzNMIC40h6hZtLUw8bVFMOSs6Cj3MvG1orX4L58rZTKKrBMr1C8eMsyyAADBojcw" +
            "d6C1LC+3bq+FMnUz4zdJtN+mbSg1MHS2bLBPqDQxrKk8sp6rBbQGM/snNJ5jL+wsAa1XNEmz6DFiLGkhxDGwL5A1BKBdNd8yOTNetpS0tjB1MLQwETbSMQA0" +
            "AICDr6Uv0jJXsEwywCZQq+wywalCL0Uw3SzvMO8wdDdXMLkl0biiMU60Qi2iqcW0bLGLL3QztKnRMCmpHLBOL2ag3x3dLLYxoTXJMcquHjaAMwg3fjQuLwmz" +
            "LDMVKeW2AABcuOq0BTREtji1JC7IsjAmQrAENb8rmquEsQGtgS8rMFI1pzP0tHs0QzSsrQA636xxqsq1ULVvLgcu0rBoMNMzvzg8se4ydysWNUkw5rZbOPAr" +
            "ULb+oJe1tzBOrhW0AAA6M+m0qDE6rYogpqR3tW0p9rT2r1MxRS2IrQ8uSrAEL1gpi7DHMMQkSbUXNsWnlLLCsyE1vLKZKJWzNKOUrIw0RTQUE2UyYTG9rUor" +
            "aLWgLloufTH5NC+3bLNnLEyeAICctOuw4a/jswysVjB2uLY2LqyqqIUz1DFTLeExujZSoWOvg4xEMBE1XrHhKhezjqr6p3czJSkqso+xFyxrL2OyvrPrM681" +
            "gTRYOBQiPK95r7I2fSCNNwKkiy1osnUlAAAZt7W01ypQtUOnaTYMMM440rNGLtmzHpHRsUouxC+9MBUuuDDCtXi0YjVDqRo0zStxNjg3B7TZqZ4mvq6WMMku" +
            "07XAMhQukLOEIoEvmjIXsC04zbQGnS+yQrM8LA0qAIC0rhGvvDVAr8KuSDIWNHEzrzCQr/AhATQ3LnsxZDEOtDA0nZj7t8+zviAfsXkzYyx8NGwvzzOFs4ev" +
            "/7ZApYq4/jQssM21mjQwMQu3FTkSOo8mHCSbLlKzUS8ytpqxAICdtJ20XrgEMj0wu7WXppwttjJVskW10LWZOSezRa1gM860FrwjtF6z6TBUNwY6GS2XHCMw" +
            "hLhfuGstTZzpq8U0IrNXMKSzarJZNn2w+rUeNiyswrWyJGs1VKzwMB0bAADsNXuy2DgFOLSu6LDyqN8pkjRdL/wwKbBnLtIvQhxGMu6r2q60MW82c7UdsqWw" +
            "RjQirz6zOjCCMEG1OTadtV42FKyTtky1YK3cG4YjqS9CMo0wgbCUt+iwdbYtN0axAIAGtLkvc7KHrbk2vZursIErDbOlKJG2XCRWtTktVzTIMnUyVSxwqYqv" +
            "aazksUe4ObD8Jgo06bkRt7gwtzY8rdI5+yDWsfOzaqrBMxUWjzH1t022sh9mOB+qEy0fOb05AADOrYotYqFzsR85XjNvNIUqfTEDLDsynzRYuJCx9DYGLRU0" +
            "rK06sWmz37UTqe24r7AvtGCvnLj/NTI4PB2OuCAv6TJCtq0017gdKCEsdK15rWiwk6qRq1AyjTMANUKkAABqMjg7gZ0Ptcs1AipSMhOysDLltSe3YjDINCss" +
            "gy47vr6yDqakODm0CbQALzItKrlovHezEDURM+2rYDJ/oVgttjUhN4C3sjeUMQo4WTbFMOYr7q1ZraeyDzYjNICyAACptRK4kLKLsT81XjpeuJak07SeK/y3" +
            "ujdhsN+wbzRipQ0xzatfsYUxsChcsbOs5LJ1ufWkTjFhNvi0Py+asTAyVC76st+x6h08MggvErZkrki17rQttIasrTR+Nau1AIArMNQzMa1kMN8sz6JJM8St" +
            "ei5jMNOvijNIJ0+wkKy+rbg1ODKGM3WtmLatq0G1Ty00Mt0px7RFsJQyNjf6uBI8IK4/tRCpLTEaLsOw1q9utUK04i5Buz80F7Q4PG40AIBSt783STDbsdM3" +
            "lyz3rVawk7h1OHOwBadwuHgyJDXVON80/bE2s3w2/rSJtPm0WbANLWOmC7kUMRWrQ7cmNt61F7A5r9w0ezV4NRGyhyzrMZu43jQ1s/k4gSwYKI6vAICTMdWq" +
            "9zKUN2w1HLT7tCOt4aZDNE+0XigLLvo2Z7ECLXQuaTNLMrmsLTj+MX+0Mi7VJiWnjijGslIlzC5wsJW55DVKrC0zcC26tpuxNzGtNH2poyx3rBw5qhiYK+qw" +
            "AIBItke1Kq+2tA43sLUhtGKxvC93MPew57ESLselC7YBtfE3crf+s465dzhALX6rwrIVtUYy7B/nMP00OS8uMOgw4LlKNBw2LLG6tJIvEDRaKzm1/DWOOAs0" +
            "S6s9rMkyAADkMvYicrEcNrIxpbIckB+2WzKkIZI0dzQ2r0StjjQXuPOvrDBInUCwX7D7LfctX7BDtUwq4anuNGSxLTN7rCWwGjdmsZM1oJlRsD8zOjXzre2s" +
            "EzXMsZy39bZ5tPkgAAB4KAM0GrRXsAg0JLq6NoS2fC+ltQ0snS5wsLmuvTRLqkSvdLQILT+zti8iuAclQLTXryaqAbG4Mf8pmit6OQy48q+dN8eol7JwuVi2" +
            "iDuXuVMz/iydMtg4prM/JVOeAADPtGMsGjnhLeA7qDXUtR69nC2AOdU4JSXrOIg5si6LM2O0MjWYoPs4XbhuNZo0AzMnNe2ymjX+LT43xTIJMICvNLSKK+go" +
            "vbehtyYxKzlurKG1/SuEt5s1kbVGtRg4AACFOLYxBjUtM+I2cDg0HGO0uS6gKE+0Kq1oqim0LqAOr4atNzTeCqmsErKAMIwzeCSzKbOy+K/wNcg0RaHRtR8y" +
            "RzFet1YkYbBfs5MzLLWCMFYzOzagsRGywy8htea1AACnMBes/7hPL4IkrS1ytVU1ArWDtO+0lDicoD6wDazrss00abUHsHAx4riUL++xyrftsd2uBrQmt262" +
            "/zSpNq8nFjZ0tVYvWa1As2O0zrHOrEIugy9THg4xWiCRtJAYAAAsNUM2JrfPsbSsWbgvspUyhLQ+K2Sx27qlMZWsXynzM5uzqLH9Lv0oSy01sRKyZzCINN+o" +
            "yyxEs9YuMji1NCwsELU6NgMsb7cgtvMrtbh1M5wvE7HhqnE1rbCAr2isAAB6s4u2pDDRNACyOTWyM3426q47svO1wrFyuBu6EqjXNgskFTQ/tBWtjjK/N7Y4" +
            "+jN1NaotQDt2tXsqF67Gq5YqtDWCr98zsbAYrvYwFLAfrCwwkjcDtau4KTM/Mrm3AAD7rvqyZCXJLiOxNi6Rrd0tMjDPK0G0hDAONCsscDGKNkgx7a/ELao0" +
            "wqp4s62gi7Esr3uuV6TutLyr/TXYIBgl26zftMe0MbkHuIyu967JJcW4SK1Br4AysS/oKxUxAIDdtbUrDrU6sWuyXbFzsmWYXbOdLOQqIrFANE+wsLHqLHq0" +
            "urUctBkzHLGfshWvFbbBpsQ06CqeqNexZDVsMXA0SLawNvGsZjWtrFutcC4NqUY3TLDcJhEubTUssHkqAAC/shC0CThds2k0szjfsQQnQ6JbrDWxl6jTtNwf" +
            "urJrrNasXKP7MtQrXS1QsmwvIjdpLgOoOi7fq/Kjijb2MkIzdba6q0Q0VqSENIQuajMyNqKnhC82sOA0AzYfNGstAICvsx82tiSQMEQvXTeZNFQ44y91tMIr" +
            "BiUGtTg4xK+ju9goTTP+NMGzty3hKmI1ELRXuxUpqTYXMaE0wCsdu8k6xKycsPA2Z7mtt4+2m7NOMFC3KDYVvZWycq8fNKO0AADUPHU2Gjf3t3a1xK0qNY40" +
            "gLe5NBm2irWaKU+uB7KFOI+0oLniMG01Ibkfry29erEcstewOa3TuUq3kyohuHYqvbgKr2q34ixnsTq0yLFloUcrxinbuUS1MbpltQKkAACpL6E0PrZSsgOw" +
            "fjTNNP4lfjLxto2gPaxZs3K6szW4s/m0M7bFtzO2eC7LL6IwoDQJIWMwGrEWL0K4USy9tPA3Fqr2Im4zPbhkOXUufbIoJOWyjbdZvGmgVqu7Nhu0AABIM284" +
            "/LaxLSWlHLTTr3A1XyuLMBAwlLbIsr8usy9RMugxLjJjrcOtG61Ftn22MLtwNMS1PqYLtYiyOTV4uOAl0LT7tFaqjjGFNM22AbGxKw8zRSy4M4UyebdCMh6s" +
            "AABduMIsPbCNLKawC7AApl2z4jPssIO0rrFLuBcvNjY/Lta3iTEvONmxJaYkv70rxbKisayxODh7tjSyfza/qYAq/THAuCexxLGqtowlbbRFrAI0dzGosJaw" +
            "kjL3NDkWAAC9IAky1rP1qIg394/BMAa0vrhVrPEsYbP4sz2qT7OWLtQyVTMUsQ0r4yQ3sva0mCmjqM+pabM6uHI0D60DPLgwLTiIMSs0qDbir+E69y6VLSin" +
            "RjQKsEO3Aq5KMBEyAADXst2vlapxLNOk+Sq1r8omkbgWNSuuJzgvtB0pJjTUspivK7G3MMSoDrXRuf2ucTIgtD+nfbbbNyG0Z7dFs8Y2lTbhrmY2BrhrOBC4" +
            "HzNlNiK32zdasfS2FioXMtY3AICZOBEzGTqxNeuvOrVKNRc4yLfbsoIgQ7eNOZIx77IDLtq6wTAzigkxwLh0NvK7t7K3r2m4AbFcqsq4PbV6M+C1iS1mNRix" +
            "QC1jszkUUqCYshiuiigzNW400Dbert60AACDtwuxYS5/umgxDzZ+tIewezVZHBI3DrESsNQwPSgXtDc2xjASNH03ozOkuMOuWh0lnbWptDZBNGIYGqfhMR+t" +
            "AjUdLRAzRjnWtaqcM7IpNFmzgi1tKDm00zbzLMSuAACpthO3YTiprr83WDQmNEK1tTAhsmW4J7GxrcM2rCc8rFg07DD9NJOyCy5grrw2pimXtYoa7C3pLyUl" +
            "UjSZuLk7mR7ztZCtPiypsKE0FS8ptOky2bDls+ssI7fqNSA3AAAEuWAwfCskLXg29iUrJHmwSreXMEGq1TJjsimlZjKUNaipJi1YtcI2qbAQtW2o+ywmtPGj" +
            "77TvKyI2OKqHNhU2YCLiMrA3wDVdN7UurjMusCk0MLT0LDkwuq9HqcsnAAAWLa6xLKLKMk6xPq5rK6g4KyxCMeQlhymqs0U3TimzqLOT9jGoJrq0iKypM+ku" +
            "ozMzJyoxlq8ONrY0HzWVsM0ukKxRtr6q9C7urFsxj7FtqUYoup8urTWfdTQyL+avAABfLk4wJ67Fp2u2iq0ANYsiNy99rvGvkjDGtnm1K7aypSQ0lDVILSmv" +
            "Qbk7KwYyNjKTspK2mbXcrR+sOTZLu+Q5u7UQtLy1kjcvNia2dLBasVEkU6ujtri0UrniOC04AIAsuOAtPLPrMYg0OyX6LlQo0rkGOMczlawtuV2zphmvNHmy" +
            "xbmNt5c1VbWEsBa26BmgsecxLLhRra6yv7FEs1ywSzAuOKww9Cl+qXgxqCYJMnsjuzQPKSU2QzR1tXktAAB2Ola037SpKvS0fa0PrGm0bTCSLMCr+DG0MAGq" +
            "BLd0Kem4s6dBOAYtWSQxn+Sskbh6qmOz1DMbrdwvtC0+nF282DQDKxG0VbNArpkt9DqYtDaz67MNLQU12a56tz4pAABZtFQ0m7cAN0Mz4C8wMH620bbYMRc0" +
            "GzAOsyS1g7PWLSSpGbhvsDC4LDHZK4A0EDW8NEs2PDVYsA8zKjSNspMyHrTMKhEtcSovK/8ueTCjLmGvhzYBNiKz26alrsAgAABcFcOlmCnztcu0GrLfsk42" +
            "ujB2Kp60BTG3rwyqJq93rEspqy2/NKYykKxeKJu1Fjc8OIQ3Oi9ipBu2RjS/K5q3IzqmJzAuOyiRMOO2xDCYsKasIbCiMkkwMreZrl0sAACMtNC1YbiMNR44" +
            "qDRGMtiz5a1wMK8xdLNOMA4svK1qN6WxWLUQsj8qK7F3tSOvoqgpsMiwTLUArkAfzDTjqcs1wrdYsNk0K65hK7ktKDTPr8UtDShtLHIxn7TwtO8rAIBrtD2z" +
            "NasVL5Gze7c4McIyjzWRupUq9DShuUwtXCs9thGjdTHYMdm5pi+uLcw1xbfdthyu8TfsHN+1pqB+NSWsRDMKrBs2RCCDutqo0rALt7EoorJpOTE24K1GMVIu" +
            "AADCMQQyASdSto81x61quAW2trKvrne0BzmwMPQ4j64SuhOtUqZPOWAztTYdNDW4+i41uSE0PzOdNUeu06wgMuW0FTQVJQ4sb635NAI1nK7Opn4t+bfYsKeh" +
            "QqypM9CwAAAXuE+zJjMJNl2227dtK+Ir8LGItvYvnLTjnaqwEil7vPcwXTPvNQMwgR5eM0qd57gHtR6z1jTsM90tGTcIORIysq1dOGArzblOte8zEaaGrS0q" +
            "ADYrKl2zUKpJrKk0AAAbNIsxYrHotBSv6zbIGHWwMTRoKOiwTzYJtIqsjDGMLTG1qKnkNwSghrdEuQenDCwdseaohy3VLt8vsjfXMywsxDPAttKu0DBXtgay" +
            "NDXmJTi1ODborJcgeywTNPgwAABsqBUsQB+fLjczcSRWNJa1p7DmNNaoczVeM9GsTS/XrRqrLKL7MAcw3J/Fuk+slImftTKw8LJ/M5OzVbFHNhC2NLilrfq1" +
            "Lrf3sw4t76/BteGy5LLlKXOuQytLL5I3AACUMEg3hLGdrbq557NYNBmp17X0MuQn/TEArV2xEDPLqrAw/6p2LuyoxKxQsASuGqoRMFUzeyT7MlcwxzfytY4w" +
            "1jdHoie01zFEt68tSLMbK3S2zzgttUqvY62kMBywAAD0LwiydLExroUzLDVTuCQvTrVjMK+3uyIlODIwti/rNTu5LzTctAoxWLETJAq2vDM8se4ylS/sNE+x" +
            "T7WELmyzSDXgtcgz5TQ2MDWwizJ9r4yt163bmhGrc6z0q5m2AACNL+evD7Rarcylxy9tMSivCauHNLw1k67Ur5uwuqlrtOCwKrVbrka6jDffNF21GDSot1Q0" +
            "p6hMMZs4vS+ltzg42i8bMAAq4q3xMs+6BTRvKWkslLbNNA62arXkNYY1AIAVuOsy+7IbN+w1iC0lMqmuI7Rpsegx/7OcsOuwVqpgOPw02reWtMwzd7gbtwK6" +
            "/zSgooc1zLQttUg0QrPEp+SyhS8nLJivLjSUMMU67zSTtcW05LNzsI8uqLHuuGaqAACnIjOuTjJNMmg0uzNCt5ukEa8OMrMwOKt+MsSxrzkiK1E4ATdbJvUx" +
            "hDX8sAwwBbNvsyUxc65wL1sh37HauNk2tTHWtbQqXS6SNUcss7H1ohG0qzijnkOc/LBpLeKpAAAWON0uyTD0kJetFikAM+orfbScMHM0HjhYL/q1KTRNLbc0" +
            "gDTDsvs2lrYJrtW36boOp4iqoLUIK7+xubQct8yz7TAKMcqgaKkGtA84DziANEythLWTJzu4wK8RMCWvAIABNVsvOjGis84yHSyEM3utujWTtPegyzSYMZAt" +
            "LybJMbstTbQTtJ6sbzDVqOY0zjDHNEUpUTRFrDM5xyq4Lz2uG7vkraoxfTVwqkwrrDTArUMqcqxXJC42wrPDNjg4AAAjr5S2kTZTMOyvRLBzOamxJSxJrPku" +
            "VLPdNgMwqardHdqonzLgtGW0fLc7scqoKTq+NTSodq0CLmI2RDbOMqUy0LUDNyYkqivssr8uETBzK6ktMS7xJPG0ArjDL5QvAABgoFAzQjDfr9SxfR0pMASl" +
            "RyyHteKyKi0VuMYegixmsjozczW+MkSxRSSGnb6tBbJeLKW1si4lsnamGLTKMFK7xrH5tCWvgbAMpd00lLR+q0+jSbH/sfk3UDiWIVa4AABwOuy1zbCjtaOs" +
            "xRyWMMmyTjKVJmg2RC/gNJWuJrkqtCG5bbGeK/GxJzQYJX+0obEUtDisQy3sNFQ16LPqMVQkCzDumhi4K7TYNPG487DPsEiuObdXsTG59bTjtG+0AABLNVg3" +
            "S7VOp/awp7V6tZgyeSz2J7k1LzLBmyq6TLCTK1yzEbTTr3Y357RktcStI7RnKY6qVbgmslszLrlnGL6yfyxLLkG1pzJGN++5ODj+MBs5LLKXqGmcEDHANYEx" +
            "AAAPrhipDLoqMf+wSzSCM0uvHjdkLhIwdCdxsJQZIKgBNT6y5q2PLSMk0aiPrIkygjGVMHG1NrGLodEnPTdXudY0+iRUJq6cx7EStLuyVzaYM06yLbEBt1et" +
            "/KoBMxU2AADFJiM2DS9lJz803alTrNGwrjFgK9w1hCFrLwA4hjRFNegtnbgQs680fy1etaMxeqgyMmyznKOSK8WoWSH/tZoslbtvNE+xALMZsQm16i6FJTY0" +
            "GDYyL7kyf6Sfrj2rAAD9pwcsezNdLnGv26+FMHGu6TBzsPQ20rjls4yupLp4tqGu0TBLMDQ1FC5uNwMzUTJ5tWswiDWyq/g2MytQN1gaiDU8MrqzsDUcNUS4" +
            "IDiUs0uxHbQqsiS0fDBar+c0AABxMfo0orsiLRKxGS9HMgCpNTHXMT8wsrLouMyypK71KS60bjY0LpS057DzqjE0jLZSsjIsJIovJ7WzrTF3K342F7oEsWO2" +
            "ajGGtd4sqqjANYO2oSqKuNE4hrD1NBY0AADprRI3xCsjscK6NLQ+rRay5SvJM6G3g7JFtcE0S7CsNMI1IDOFNZE3UzHCslux1CJ8ruI01jgzNOsuoy63u2Q5" +
            "a7Jkv1GwER+ktM6zlTBrNGY2O7uNtkWxrqhgOfEzAAA+uZ0yDqgMrrMwRDR8r+mrXytCsRw5OTS+sdevESo7OLCl4q0Rt+U4PLEksN6xLiQXMEM0H7byNKWx" +
            "2LS1Kcy5DazWr56zq7YwNI+wdrQkLWozf7TroaYwkjbFM52zAIBkNTO1NLu/DKel1y6cNe22ni6tJyI00KYfqZ0tKrewrsu1A7psLZEsirRFtoau358qrJe2" +
            "3rXIMPaoTbU9s6gztyujtaQw6ipqs1EvQbUIMskuQTdrMFwzXadFMrgwAAA1NIatHDRuLXutZywBrZc0naUXNRUp5zNMJ4GwO60vNUel4DDjKeI1EzWgKsIu" +
            "C7QGNTU3iTEspzaxJCijNZoSfjXOMNg1pCzgMIugQ7eNsyGtXzR6s82s4jB1tc+z4q4INgA0FTFZH4Ar+qhcsq0z07UEKcYxDq9lMk44PDDiOXk05rIjtL6s" +
            "jjR0qXAflTJ1NVquUCfgtSKdC61fL+gxJLGEu064pD2kveasvLJOMJg6TCGxufq7GjgZPEC8obqKuRsnSLaYs0u8LjmvIrw3m7m/tYUyYq/8udo4k7isL3Su" +
            "yDyks/oyr7q8tf419TMMPDK2uCwguyC5IDbLMyUx8TbHtNu6Z7M8OBm5dTqUMLa4LCI+OzCoQbcRt/Q+QLlyu3677q0VL4m5ZrVPsPI4jLM5JmO8KDktLyA5" +
            "irWZM9m0jrllMNq7oLIFN6g2AIAAgAAAAAAAAOg4HLzyt1w2IbpaNy05srjMuiK1+bVwO+K81y1mMQg3hbcTKus2brhIOFq1qbwkuWmxazb7MMW8jLrcNlw2" +
            "7Cmzsdm3jDdqMdovxDeIvIG0Lq8hug2y6zS5NRguGbm+t0E2Tq6zL6cvSCqSurctn7QTsn40cDgRuOA5oTb6M5MtsbyPs6M1kLYWvGg5ZDbruS06zy0xsIy3" +
            "nbK1OVM64axzjGatgzettOC6ErYyPUEtD7XrvCs4R7hhMXk9iKjeNak4TbgNuyA0IzYOunStA7cPO2c1AzpkNBG9rjIWOQi95badMDitPCFEu8I3rzdLuaat" +
            "XLCUO304n7bHMga47rG5N2G3VLgWtKEy+zq0OaG1ULFxGAQ4cay1L6K7brmLqcMw7LRtNUE4Yq2YrQ==";

        // A hand of each pose from the photos nobody trained on, and what the network makes of it.
        public static readonly float[][] Hands =
        {
            new[] { 0.000f, 0.000f, 0.383f, 0.219f, 0.501f, 0.607f, 0.051f, 0.781f, -0.389f, 0.896f, 0.494f, 1.417f, 0.559f, 2.097f, 0.534f, 2.526f, 0.509f, 2.909f, 0.000f, 1.460f, -0.109f, 2.194f, -0.264f, 2.669f, -0.381f, 3.077f, -0.404f, 1.285f, -0.647f, 1.487f, -0.552f, 0.990f, -0.427f, 0.635f, -0.729f, 0.968f, -0.898f, 0.965f, -0.760f, 0.604f, -0.591f, 0.340f },
            new[] { 0.000f, -0.000f, 0.647f, 0.409f, 0.919f, 0.985f, 0.850f, 1.552f, 0.736f, 1.974f, 0.428f, 1.495f, 0.430f, 2.406f, 0.426f, 2.939f, 0.406f, 3.342f, -0.000f, 1.481f, 0.070f, 2.454f, 0.086f, 3.037f, 0.105f, 3.473f, -0.393f, 1.373f, -0.311f, 2.290f, -0.254f, 2.858f, -0.185f, 3.283f, -0.761f, 1.176f, -0.771f, 1.839f, -0.723f, 2.262f, -0.655f, 2.613f },
            new[] { 0.000f, -0.000f, 0.492f, 0.294f, 0.892f, 0.704f, 1.218f, 0.995f, 1.358f, 1.338f, 0.323f, 1.649f, 0.652f, 2.081f, 0.942f, 1.838f, 1.103f, 1.537f, 0.000f, 1.745f, 0.112f, 2.451f, 0.320f, 2.919f, 0.483f, 3.329f, -0.325f, 1.610f, -0.494f, 2.310f, -0.522f, 2.810f, -0.505f, 3.258f, -0.598f, 1.275f, -0.954f, 1.742f, -1.147f, 2.111f, -1.275f, 2.470f },
            new[] { 0.000f, -0.000f, 0.868f, 0.469f, 1.311f, 0.951f, 1.588f, 1.328f, 1.599f, 1.740f, 0.412f, 1.582f, 0.586f, 2.174f, 1.238f, 2.053f, 1.539f, 1.849f, 0.000f, 1.576f, 0.102f, 2.291f, 0.966f, 2.159f, 1.418f, 1.923f, -0.386f, 1.508f, -0.336f, 2.240f, 0.607f, 2.165f, 1.180f, 1.932f, -0.664f, 1.356f, -0.223f, 1.873f, 0.543f, 1.921f, 1.098f, 1.825f },
            new[] { 0.000f, -0.000f, -0.576f, 0.399f, -1.079f, 0.953f, -1.554f, 1.269f, -1.972f, 1.401f, -0.371f, 1.529f, -0.507f, 2.001f, -0.555f, 1.622f, -0.521f, 1.235f, 0.000f, 1.553f, -0.097f, 2.106f, -0.237f, 1.725f, -0.223f, 1.348f, 0.374f, 1.462f, 0.357f, 2.093f, 0.167f, 1.806f, 0.131f, 1.439f, 0.754f, 1.299f, 0.806f, 1.803f, 0.553f, 1.703f, 0.395f, 1.453f },
        };

        public static readonly float[][] Poses =
        {
            new[] { 1.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f },
            new[] { 0.0035f, 0.9964f, 0.0000f, 0.0000f, 0.0000f },
            new[] { 0.0001f, 0.0000f, 0.9999f, 0.0000f, 0.0000f },
            new[] { 0.0001f, 0.0000f, 0.0000f, 0.9999f, 0.0000f },
            new[] { 0.0009f, 0.0000f, 0.0000f, 0.0000f, 0.9991f },
        };
    }
}
