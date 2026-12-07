/**
 * HuongCake Dynamic VietQR Generator (Offline + Hybrid Fallback)
 * Standard NAPAS 247 EMVCo QR Code Generator
 * Bank: MB Bank (BIN: 970422) | STK: 0957586241 | TIEM BANH HUONG CAKE
 */
(function(window) {
    'use strict';

    function QR8bitByte(data) {
        this.mode = 4;
        this.data = data;
    }
    QR8bitByte.prototype = {
        getLength: function() {
            return this.bytes.length;
        },
        write: function(buffer) {
            for (var i = 0; i < this.bytes.length; i++) {
                buffer.put(this.bytes[i], 8);
            }
        }
    };
    Object.defineProperty(QR8bitByte.prototype, 'bytes', {
        get: function() {
            if (this._bytes) return this._bytes;
            var bytes = [];
            for (var i = 0; i < this.data.length; i++) {
                var c = this.data.charCodeAt(i);
                if (c < 128) {
                    bytes.push(c);
                } else if (c < 2048) {
                    bytes.push((c >> 6) | 192);
                    bytes.push((c & 63) | 128);
                } else if (c < 65536) {
                    bytes.push((c >> 12) | 224);
                    bytes.push(((c >> 6) & 63) | 128);
                    bytes.push((c & 63) | 128);
                } else {
                    bytes.push((c >> 18) | 240);
                    bytes.push(((c >> 12) & 63) | 128);
                    bytes.push((c & 63) | 128);
                    bytes.push((c & 63) | 128);
                }
            }
            this._bytes = bytes;
            return bytes;
        }
    });

    var QRMath = {
        glog: function(n) {
            if (n < 1) throw new Error("glog(" + n + ")");
            return QRMath.LOG_TABLE[n];
        },
        gexp: function(n) {
            while (n < 0) n += 255;
            while (n >= 256) n -= 255;
            return QRMath.EXP_TABLE[n];
        },
        EXP_TABLE: new Array(256),
        LOG_TABLE: new Array(256)
    };
    for (var i = 0; i < 8; i++) QRMath.EXP_TABLE[i] = 1 << i;
    for (var i = 8; i < 256; i++) QRMath.EXP_TABLE[i] = QRMath.EXP_TABLE[i - 4] ^ QRMath.EXP_TABLE[i - 5] ^ QRMath.EXP_TABLE[i - 6] ^ QRMath.EXP_TABLE[i - 8];
    for (var i = 0; i < 255; i++) QRMath.LOG_TABLE[QRMath.EXP_TABLE[i]] = i;

    function QRPolynomial(num, shift) {
        if (num.length == undefined) throw new Error(num.length + "/" + shift);
        var offset = 0;
        while (offset < num.length && num[offset] == 0) offset++;
        this.num = new Array(num.length - offset + shift);
        for (var i = 0; i < num.length - offset; i++) this.num[i] = num[offset + i];
        for (var i = 0; i < shift; i++) this.num[num.length - offset + i] = 0;
    }
    QRPolynomial.prototype = {
        get: function(index) { return this.num[index]; },
        getLength: function() { return this.num.length; },
        multiply: function(e) {
            var num = new Array(this.getLength() + e.getLength() - 1);
            for (var i = 0; i < this.getLength(); i++) {
                for (var j = 0; j < e.getLength(); j++) {
                    var a = this.get(i), b = e.get(j);
                    num[i + j] ^= (a == 0 || b == 0) ? 0 : QRMath.gexp(QRMath.glog(a) + QRMath.glog(b));
                }
            }
            return new QRPolynomial(num, 0);
        },
        mod: function(e) {
            if (this.getLength() - e.getLength() < 0) return this;
            var ratio = QRMath.glog(this.get(0)) - QRMath.glog(e.get(0));
            var num = new Array(this.getLength());
            for (var i = 0; i < this.getLength(); i++) num[i] = this.get(i);
            for (var i = 0; i < e.getLength(); i++) {
                var val = e.get(i);
                num[i] ^= (val == 0) ? 0 : QRMath.gexp(QRMath.glog(val) + ratio);
            }
            return new QRPolynomial(num, 0).mod(e);
        }
    };

    var QRRSBlock = {
        RS_BLOCK_TABLE: [
            [1, 26, 19], [1, 26, 16], [1, 26, 13], [1, 26, 9],
            [1, 44, 34], [1, 44, 28], [1, 44, 22], [1, 44, 16],
            [1, 70, 55], [1, 70, 44], [2, 35, 17], [2, 35, 13],
            [1, 100, 80], [2, 50, 32], [2, 50, 24], [4, 25, 9],
            [1, 134, 108], [2, 67, 43], [2, 33, 15, 2, 34, 16], [2, 33, 11, 2, 34, 12],
            [2, 86, 68], [4, 43, 27], [4, 43, 19], [4, 43, 15],
            [2, 98, 78], [4, 49, 31], [2, 32, 14, 4, 33, 15], [4, 39, 13, 1, 40, 14],
            [2, 121, 97], [2, 60, 38, 2, 61, 39], [4, 40, 18, 2, 41, 19], [4, 40, 14, 2, 41, 15],
            [2, 146, 116], [3, 58, 36, 2, 59, 37], [4, 36, 16, 4, 37, 17], [4, 36, 12, 4, 37, 13],
            [2, 86, 68, 2, 87, 69], [4, 69, 43, 1, 70, 44], [6, 43, 19, 2, 44, 20], [6, 43, 15, 2, 44, 16],
            [4, 101, 81], [1, 148, 116, 4, 149, 117], [4, 56, 30, 4, 57, 31], [3, 36, 12, 8, 37, 13],
            [2, 116, 92, 2, 117, 93], [6, 58, 36, 2, 59, 37], [4, 46, 20, 6, 47, 21], [7, 42, 14, 4, 43, 15],
            [4, 133, 107], [8, 59, 37, 1, 60, 38], [8, 44, 20, 4, 45, 21], [12, 33, 11, 4, 34, 12],
            [3, 145, 115, 1, 146, 116], [4, 64, 40, 5, 65, 41], [11, 36, 16, 5, 37, 17], [11, 36, 12, 5, 37, 13]
        ],
        getRSBlocks: function(typeNumber, errorCorrectionLevel) {
            var rsBlock = QRRSBlock.getRsBlockTable(typeNumber, errorCorrectionLevel);
            if (rsBlock == undefined) throw new Error("bad rs block @ typeNumber:" + typeNumber);
            var length = rsBlock.length / 3;
            var list = [];
            for (var i = 0; i < length; i++) {
                var count = rsBlock[i * 3 + 0];
                var totalCount = rsBlock[i * 3 + 1];
                var dataCount = rsBlock[i * 3 + 2];
                for (var j = 0; j < count; j++) {
                    list.push({ totalCount: totalCount, dataCount: dataCount });
                }
            }
            return list;
        },
        getRsBlockTable: function(typeNumber, errorCorrectionLevel) {
            switch (errorCorrectionLevel) {
                case 1: return QRRSBlock.RS_BLOCK_TABLE[(typeNumber - 1) * 4 + 0];
                case 0: return QRRSBlock.RS_BLOCK_TABLE[(typeNumber - 1) * 4 + 1];
                case 3: return QRRSBlock.RS_BLOCK_TABLE[(typeNumber - 1) * 4 + 2];
                case 2: return QRRSBlock.RS_BLOCK_TABLE[(typeNumber - 1) * 4 + 3];
                default: return undefined;
            }
        }
    };

    function QRBitBuffer() {
        this.buffer = [];
        this.length = 0;
    }
    QRBitBuffer.prototype = {
        get: function(index) {
            var bufIndex = Math.floor(index / 8);
            return ((this.buffer[bufIndex] >>> (7 - index % 8)) & 1) == 1;
        },
        put: function(num, length) {
            for (var i = 0; i < length; i++) {
                this.putBit(((num >>> (length - i - 1)) & 1) == 1);
            }
        },
        putBit: function(bit) {
            var bufIndex = Math.floor(this.length / 8);
            if (this.buffer.length <= bufIndex) this.buffer.push(0);
            if (bit) this.buffer[bufIndex] |= (0x80 >>> (this.length % 8));
            this.length++;
        }
    };

    function QRCodeModel(typeNumber, errorCorrectionLevel) {
        this.typeNumber = typeNumber;
        this.errorCorrectionLevel = errorCorrectionLevel;
        this.modules = null;
        this.moduleCount = 0;
        this.dataList = [];
    }
    QRCodeModel.prototype = {
        addData: function(data) {
            this.dataList.push(new QR8bitByte(data));
        },
        isDark: function(row, col) {
            if (row < 0 || this.moduleCount <= row || col < 0 || this.moduleCount <= col) {
                throw new Error(row + "," + col);
            }
            return this.modules[row][col];
        },
        getModuleCount: function() {
            return this.moduleCount;
        },
        make: function() {
            if (this.typeNumber < 1) {
                var typeNumber = 1;
                for (typeNumber = 1; typeNumber < 14; typeNumber++) {
                    var rsBlocks = QRRSBlock.getRSBlocks(typeNumber, this.errorCorrectionLevel);
                    var totalDataCount = 0;
                    for (var i = 0; i < rsBlocks.length; i++) totalDataCount += rsBlocks[i].dataCount;
                    var totalBytes = 0;
                    for (var i = 0; i < this.dataList.length; i++) totalBytes += this.dataList[i].getLength();
                    if (totalBytes <= totalDataCount - 3) break;
                }
                this.typeNumber = typeNumber;
            }
            this.makeImpl(false, this.getBestMaskPattern());
        },
        makeImpl: function(test, maskPattern) {
            this.moduleCount = this.typeNumber * 4 + 17;
            this.modules = new Array(this.moduleCount);
            for (var row = 0; row < this.moduleCount; row++) {
                this.modules[row] = new Array(this.moduleCount);
                for (var col = 0; col < this.moduleCount; col++) {
                    this.modules[row][col] = null;
                }
            }
            this.setupPositionProbePattern(0, 0);
            this.setupPositionProbePattern(this.moduleCount - 7, 0);
            this.setupPositionProbePattern(0, this.moduleCount - 7);
            this.setupTimingPattern();
            this.setupTypeInfo(test, maskPattern);
            if (this.typeNumber >= 7) this.setupTypeNumber(test);
            var data = QRCodeModel.createData(this.typeNumber, this.errorCorrectionLevel, this.dataList);
            this.mapData(data, maskPattern);
        },
        setupPositionProbePattern: function(row, col) {
            for (var r = -1; r <= 7; r++) {
                if (row + r <= -1 || this.moduleCount <= row + r) continue;
                for (var c = -1; c <= 7; c++) {
                    if (col + c <= -1 || this.moduleCount <= col + c) continue;
                    if ((0 <= r && r <= 6 && (c == 0 || c == 6)) || (0 <= c && c <= 6 && (r == 0 || r == 6)) || (2 <= r && r <= 4 && 2 <= c && c <= 4)) {
                        this.modules[row + r][col + c] = true;
                    } else {
                        this.modules[row + r][col + c] = false;
                    }
                }
            }
        },
        setupTimingPattern: function() {
            for (var r = 8; r < this.moduleCount - 8; r++) {
                if (this.modules[r][6] != null) continue;
                this.modules[r][6] = (r % 2 == 0);
            }
            for (var c = 8; c < this.moduleCount - 8; c++) {
                if (this.modules[6][c] != null) continue;
                this.modules[6][c] = (c % 2 == 0);
            }
        },
        setupTypeInfo: function(test, maskPattern) {
            var data = (this.errorCorrectionLevel << 3) | maskPattern;
            var bits = QRCodeModel.getBCHTypeInfo(data);
            for (var i = 0; i < 15; i++) {
                var mod = (!test && ((bits >> i) & 1) == 1);
                if (i < 6) this.modules[i][8] = mod;
                else if (i < 8) this.modules[i + 1][8] = mod;
                else this.modules[this.moduleCount - 15 + i][8] = mod;

                if (i < 8) this.modules[8][this.moduleCount - i - 1] = mod;
                else if (i < 9) this.modules[8][15 - i - 1 + 1] = mod;
                else this.modules[8][15 - i - 1] = mod;
            }
            this.modules[this.moduleCount - 8][8] = (!test);
        },
        setupTypeNumber: function(test) {
            var bits = QRCodeModel.getBCHTypeNumber(this.typeNumber);
            for (var i = 0; i < 18; i++) {
                var mod = (!test && ((bits >> i) & 1) == 1);
                this.modules[Math.floor(i / 3)][i % 3 + this.moduleCount - 8 - 3] = mod;
                this.modules[i % 3 + this.moduleCount - 8 - 3][Math.floor(i / 3)] = mod;
            }
        },
        mapData: function(data, maskPattern) {
            var inc = -1, row = this.moduleCount - 1, bitIndex = 7, byteIndex = 0;
            var maskFunc = QRCodeModel.getMaskFunction(maskPattern);
            for (var col = this.moduleCount - 1; col > 0; col -= 2) {
                if (col == 6) col--;
                while (true) {
                    for (var c = 0; c < 2; c++) {
                        if (this.modules[row][col - c] == null) {
                            var dark = false;
                            if (byteIndex < data.length) {
                                dark = (((data[byteIndex] >>> bitIndex) & 1) == 1);
                            }
                            var mask = maskFunc(row, col - c);
                            if (mask) dark = !dark;
                            this.modules[row][col - c] = dark;
                            bitIndex--;
                            if (bitIndex == -1) {
                                byteIndex++;
                                bitIndex = 7;
                            }
                        }
                    }
                    row += inc;
                    if (row < 0 || this.moduleCount <= row) {
                        row -= inc;
                        inc = -inc;
                        break;
                    }
                }
            }
        },
        getBestMaskPattern: function() {
            var minLostPoint = 0, pattern = 0;
            for (var i = 0; i < 8; i++) {
                this.makeImpl(true, i);
                var lostPoint = QRCodeModel.getLostPoint(this);
                if (i == 0 || minLostPoint > lostPoint) {
                    minLostPoint = lostPoint;
                    pattern = i;
                }
            }
            return pattern;
        }
    };

    QRCodeModel.createData = function(typeNumber, errorCorrectionLevel, dataList) {
        var rsBlocks = QRRSBlock.getRSBlocks(typeNumber, errorCorrectionLevel);
        var buffer = new QRBitBuffer();
        for (var i = 0; i < dataList.length; i++) {
            var data = dataList[i];
            buffer.put(data.mode, 4);
            buffer.put(data.getLength(), typeNumber < 10 ? 8 : 16);
            data.write(buffer);
        }
        var totalDataCount = 0;
        for (var i = 0; i < rsBlocks.length; i++) totalDataCount += rsBlocks[i].dataCount;
        if (buffer.length + 4 <= totalDataCount * 8) buffer.put(0, 4);
        while (buffer.length % 8 != 0) buffer.putBit(false);
        while (true) {
            if (buffer.length >= totalDataCount * 8) break;
            buffer.put(0xec, 8);
            if (buffer.length >= totalDataCount * 8) break;
            buffer.put(0x11, 8);
        }
        return QRCodeModel.createBytes(buffer, rsBlocks);
    };

    QRCodeModel.createBytes = function(buffer, rsBlocks) {
        var offset = 0, maxDcCount = 0, maxEcCount = 0;
        var dcdata = new Array(rsBlocks.length), ecdata = new Array(rsBlocks.length);
        for (var r = 0; r < rsBlocks.length; r++) {
            var dcCount = rsBlocks[r].dataCount;
            var ecCount = rsBlocks[r].totalCount - dcCount;
            maxDcCount = Math.max(maxDcCount, dcCount);
            maxEcCount = Math.max(maxEcCount, ecCount);
            dcdata[r] = new Array(dcCount);
            for (var i = 0; i < dcdata[r].length; i++) {
                dcdata[r][i] = 0xff & buffer.buffer[i + offset];
            }
            offset += dcCount;
            var rsPoly = QRCodeModel.getErrorCorrectPolynomial(ecCount);
            var rawPoly = new QRPolynomial(dcdata[r], rsPoly.getLength() - 1);
            var modPoly = rawPoly.mod(rsPoly);
            ecdata[r] = new Array(rsPoly.getLength() - 1);
            for (var i = 0; i < ecdata[r].length; i++) {
                var modIndex = i + modPoly.getLength() - ecdata[r].length;
                ecdata[r][i] = (modIndex >= 0) ? modPoly.get(modIndex) : 0;
            }
        }
        var totalCodeCount = 0;
        for (var i = 0; i < rsBlocks.length; i++) totalCodeCount += rsBlocks[i].totalCount;
        var data = new Array(totalCodeCount), index = 0;
        for (var i = 0; i < maxDcCount; i++) {
            for (var r = 0; r < rsBlocks.length; r++) {
                if (i < dcdata[r].length) data[index++] = dcdata[r][i];
            }
        }
        for (var i = 0; i < maxEcCount; i++) {
            for (var r = 0; r < rsBlocks.length; r++) {
                if (i < ecdata[r].length) data[index++] = ecdata[r][i];
            }
        }
        return data;
    };

    QRCodeModel.getErrorCorrectPolynomial = function(errorCorrectLength) {
        var a = new QRPolynomial([1], 0);
        for (var i = 0; i < errorCorrectLength; i++) {
            a = a.multiply(new QRPolynomial([1, QRMath.gexp(i)], 0));
        }
        return a;
    };

    QRCodeModel.getMaskFunction = function(maskPattern) {
        switch (maskPattern) {
            case 0: return function(i, j) { return (i + j) % 2 == 0; };
            case 1: return function(i, j) { return i % 2 == 0; };
            case 2: return function(i, j) { return j % 3 == 0; };
            case 3: return function(i, j) { return (i + j) % 3 == 0; };
            case 4: return function(i, j) { return (Math.floor(i / 2) + Math.floor(j / 3)) % 2 == 0; };
            case 5: return function(i, j) { return (i * j) % 2 + (i * j) % 3 == 0; };
            case 6: return function(i, j) { return ((i * j) % 2 + (i * j) % 3) % 2 == 0; };
            case 7: return function(i, j) { return ((i * j) % 3 + (i + j) % 2) % 2 == 0; };
            default: throw new Error("bad maskPattern:" + maskPattern);
        }
    };

    QRCodeModel.getLostPoint = function(qrCode) {
        var moduleCount = qrCode.getModuleCount();
        var lostPoint = 0;
        for (var row = 0; row < moduleCount; row++) {
            for (var col = 0; col < moduleCount; col++) {
                var sameCount = 0;
                var dark = qrCode.isDark(row, col);
                for (var r = -1; r <= 1; r++) {
                    if (row + r < 0 || moduleCount <= row + r) continue;
                    for (var c = -1; c <= 1; c++) {
                        if (col + c < 0 || moduleCount <= col + c || (r == 0 && c == 0)) continue;
                        if (dark == qrCode.isDark(row + r, col + c)) sameCount++;
                    }
                }
                if (sameCount > 5) lostPoint += (3 + sameCount - 5);
            }
        }
        return lostPoint;
    };

    QRCodeModel.getBCHTypeInfo = function(data) {
        var d = data << 10;
        while (QRCodeModel.getBCHDigit(d) - QRCodeModel.getBCHDigit(1335) >= 0) {
            d ^= (1335 << (QRCodeModel.getBCHDigit(d) - QRCodeModel.getBCHDigit(1335)));
        }
        return ((data << 10) | d) ^ 21522;
    };

    QRCodeModel.getBCHTypeNumber = function(data) {
        var d = data << 12;
        while (QRCodeModel.getBCHDigit(d) - QRCodeModel.getBCHDigit(7973) >= 0) {
            d ^= (7973 << (QRCodeModel.getBCHDigit(d) - QRCodeModel.getBCHDigit(7973)));
        }
        return (data << 12) | d;
    };

    QRCodeModel.getBCHDigit = function(data) {
        var digit = 0;
        while (data != 0) {
            digit++;
            data >>>= 1;
        }
        return digit;
    };

    // Helper EMVCo CRC-CCITT
    function crc16ccitt(str) {
        var crc = 0xFFFF;
        for (var c = 0; c < str.length; c++) {
            crc ^= str.charCodeAt(c) << 8;
            for (var i = 0; i < 8; i++) {
                if ((crc & 0x8000) !== 0) {
                    crc = ((crc << 1) ^ 0x1021) & 0xFFFF;
                } else {
                    crc = (crc << 1) & 0xFFFF;
                }
            }
        }
        return crc.toString(16).toUpperCase().padStart(4, '0');
    }

    function padLen(val) {
        return (val.length < 10 ? '0' : '') + val.length;
    }

    // Main Helper Object
    var OmniQR = {
        DEFAULT_BIN: '970422', // MB Bank
        DEFAULT_ACCOUNT: '0957586241',
        DEFAULT_NAME: 'TIEM BANH HUONG CAKE',

        buildVietQrPayload: function(amount, memo, accountNo, bankBin) {
            bankBin = bankBin || this.DEFAULT_BIN;
            accountNo = accountNo || this.DEFAULT_ACCOUNT;
            var binTag = '00' + padLen(bankBin) + bankBin;
            var accTag = '01' + padLen(accountNo) + accountNo;
            var sub01 = binTag + accTag;
            var tag38_sub01 = '01' + padLen(sub01) + sub01;
            var tag38_guid = '0010A000000727';
            var tag38_service = '0208QRIBFTTA';
            var tag38_content = tag38_guid + tag38_sub01 + tag38_service;
            var tag38 = '38' + padLen(tag38_content) + tag38_content;

            var tag53 = '5303704'; // Currency VND
            var roundedAmount = Math.max(0, Math.round(Number(amount) || 0));
            var amtStr = roundedAmount > 0 ? roundedAmount.toString() : '';
            var tag54 = amtStr ? ('54' + padLen(amtStr) + amtStr) : '';
            var tag58 = '5802VN';

            var cleanMemo = (memo || 'HUONG CAKE POS').replace(/[^a-zA-Z0-9 -]/g, '').trim();
            if (!cleanMemo) cleanMemo = 'HUONG CAKE POS';
            var sub08 = '08' + padLen(cleanMemo) + cleanMemo;
            var tag62 = '62' + padLen(sub08) + sub08;

            var poiMethod = roundedAmount > 0 ? '010212' : '010211';
            var raw = '000201' + poiMethod + tag38 + tag53 + tag54 + tag58 + tag62 + '6304';
            var crc = crc16ccitt(raw);
            return raw + crc;
        },

        generateSvg: function(text, size, margin) {
            size = size || 260;
            margin = margin !== undefined ? margin : 2;
            var qr = new QRCodeModel(0, 1); // Level M
            qr.addData(text);
            qr.make();
            var count = qr.getModuleCount();
            var fullCount = count + margin * 2;
            var cellSize = size / fullCount;

            var svg = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ' + size + ' ' + size + '" width="' + size + '" height="' + size + '" style="max-width:100%;height:auto;display:block;margin:auto;">'];
            svg.push('<rect width="' + size + '" height="' + size + '" fill="#ffffff" rx="10" />');
            svg.push('<path fill="#111827" d="');
            var path = '';
            for (var r = 0; r < count; r++) {
                for (var c = 0; c < count; c++) {
                    if (qr.isDark(r, c)) {
                        var x = Math.round((c + margin) * cellSize * 10) / 10;
                        var y = Math.round((r + margin) * cellSize * 10) / 10;
                        var w = Math.round(cellSize * 10) / 10;
                        path += 'M' + x + ' ' + y + 'h' + w + 'v' + w + 'h-' + w + 'z ';
                    }
                }
            }
            svg.push(path.trim());
            svg.push('" />');
            svg.push('</svg>');
            return svg.join('');
        },

        renderVietQr: function(containerId, options) {
            options = options || {};
            var el = typeof containerId === 'string' ? document.getElementById(containerId) : containerId;
            if (!el) return;

            var amount = Number(options.amount) || 0;
            var memo = options.memo || 'HUONG CAKE POS';
            var accountNo = options.accountNo || this.DEFAULT_ACCOUNT;
            var bankBin = options.bankBin || this.DEFAULT_BIN;
            var accountName = options.accountName || this.DEFAULT_NAME;
            var size = options.size || 250;

            var payload = this.buildVietQrPayload(amount, memo, accountNo, bankBin);
            var svgContent = this.generateSvg(payload, size);

            var formattedAmt = new Intl.NumberFormat('vi-VN').format(amount);

            el.innerHTML = `
                <div class="vietqr-card bg-white border border-success-subtle rounded-4 p-3 shadow-sm text-center position-relative" style="max-width: 320px; margin: 0 auto;">
                    <!-- HEADER NGÂN HÀNG -->
                    <div class="d-flex align-items-center justify-content-between pb-2 mb-2 border-bottom">
                        <div class="d-flex align-items-center gap-2">
                            <span class="badge bg-primary px-2 py-1 fw-bold font-monospace">MB BANK</span>
                            <span class="fw-bold text-dark small">VietQR Chuẩn QG</span>
                        </div>
                        <span class="badge bg-success-subtle text-success small border border-success-subtle"><i class="bi bi-shield-check me-1"></i>Napas 247</span>
                    </div>

                    <!-- MÃ QR CODE THỰC SỰ (VECTOR SVG CHUẨN) -->
                    <div class="p-2 bg-light rounded-3 d-inline-block border mb-2 shadow-inner qr-svg-holder">
                        ${svgContent}
                    </div>

                    <!-- BADGE SỐ TIỀN KHÁCH CẦN TRẢ (CỰC KỲ NỔI BẬT) -->
                    <div class="badge bg-success text-white fs-5 w-100 py-2 rounded-3 fw-bold mb-2 shadow-sm font-monospace">
                        ${formattedAmt} đ
                    </div>

                    <!-- THÔNG TIN TÀI KHOẢN -->
                    <div class="small text-start bg-light p-2 rounded-3 border">
                        <div class="d-flex justify-content-between mb-1">
                            <span class="text-muted">STK MB:</span>
                            <strong class="text-dark font-monospace">${accountNo}</strong>
                        </div>
                        <div class="d-flex justify-content-between mb-1">
                            <span class="text-muted">Chủ TK:</span>
                            <strong class="text-dark">${accountName}</strong>
                        </div>
                        <div class="d-flex justify-content-between">
                            <span class="text-muted">Nội dung:</span>
                            <strong class="text-success font-monospace">${memo}</strong>
                        </div>
                    </div>
                </div>
            `;
        }
    };

    if (typeof module !== 'undefined' && module.exports) {
        module.exports = OmniQR;
    }
    if (typeof window !== 'undefined') {
        window.OmniQR = OmniQR;
    }
})(typeof window !== 'undefined' ? window : global);
